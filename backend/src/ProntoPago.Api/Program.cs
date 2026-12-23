using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Cors.Infrastructure;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi.Models;
using ProntoPago.Api.Http;
using ProntoPago.Application;
using ProntoPago.Application.Ports;
using ProntoPago.Domain.Errors;
using ProntoPago.Infrastructure;
using ProntoPago.Infrastructure.Options;
using ProntoPago.Infrastructure.Persistence;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddApplication().AddInfrastructure();
builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<ICorrelationContext, RequestCorrelation>();
builder.Services.AddScoped<IStoredResponseRenderer, ProntoPago.Api.Responses.EnvelopeRenderer>();

// Las rutas /dev existen solo con Development y Dev:EnableHooks (ADR-014 punto 10). Se evalúa al descubrir controladores.
WebApplication? built = null;
bool DevHooksEnabled() => built is not null && built.Environment.IsDevelopment() && built.Configuration.GetValue<bool>("Dev:EnableHooks");

// Cuerpos estrictos (ADR-014 punto 3): una propiedad desconocida es VALIDATION_ERROR.
builder.Services.AddControllers()
    .ConfigureApplicationPartManager(m => m.FeatureProviders.Add(new DevControllerFeatureProvider(DevHooksEnabled)))
    .AddJsonOptions(o =>
    {
        o.JsonSerializerOptions.UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow;
        o.JsonSerializerOptions.Encoder = ApiJson.Encoder;
    })
    .ConfigureApiBehaviorOptions(o => o.InvalidModelStateResponseFactory = ctx =>
    {
        var fields = ctx.ModelState
            .Where(e => e.Value is { Errors.Count: > 0 })
            .Select(e => ModelErrors.ToField(e.Key, e.Value!.Errors[0].ErrorMessage))
            .ToList();
        throw new ProntoPagoException(ErrorCode.ValidationError, "La solicitud tiene datos inválidos.", fields);
    });

builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer();
builder.Services.AddOptions<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme)
    .Configure<IOptions<AuthOptions>, IClock>((o, auth, clock) =>
    {
        o.MapInboundClaims = false;
        o.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidIssuer = AuthOptions.Issuer,
            ValidateAudience = true,
            ValidAudience = AuthOptions.Audience,
            ValidateIssuerSigningKey = true,
            IssuerSigningKey = new SymmetricSecurityKey(auth.Value.SigningKeyBytes),
            ValidAlgorithms = [SecurityAlgorithms.HmacSha256],
            RequireExpirationTime = true,
            ValidateLifetime = true,
            ClockSkew = TimeSpan.Zero,
            // La vigencia usa el reloj de negocio (ADR-004 punto 8).
            LifetimeValidator = (notBefore, expires, _, _) =>
                expires is not null
                && clock.Now.UtcDateTime < expires
                && (notBefore is null || clock.Now.UtcDateTime >= notBefore),
            NameClaimType = "sub",
            RoleClaimType = "role",
        };
        o.Events = new JwtBearerEvents
        {
            // Un solo cuerpo sin distinguir ausente, vencido o alterado (ADR-012 punto 5).
            OnChallenge = async ctx =>
            {
                ctx.HandleResponse();
                await ErrorWriter.WriteAsync(ctx.HttpContext, ErrorCode.Unauthenticated, "Se requiere un token válido.");
            },
            OnForbidden = ctx => ErrorWriter.WriteAsync(ctx.HttpContext, ErrorCode.Forbidden, "No tiene permiso para esta operación."),
        };
    });
builder.Services.AddAuthorization(o =>
    o.FallbackPolicy = new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build());

// CORS por configuración, sin comodines ni credenciales (ADR-012 punto 10).
builder.Services.AddCors();
builder.Services.AddOptions<CorsOptions>().Configure<IConfiguration>((o, cfg) =>
{
    var origins = cfg.GetSection("Cors:AllowedOrigins").Get<string[]>() ?? ["http://localhost:4200"];
    if (origins.Any(x => x.Contains('*')))
    {
        throw new InvalidOperationException("Cors:AllowedOrigins no admite comodines.");
    }

    o.AddDefaultPolicy(p => p.WithOrigins(origins)
        .WithMethods("GET", "POST", "PUT", "OPTIONS")
        .WithHeaders("Authorization", "Content-Type", "Idempotency-Key", "X-Correlation-Id")
        .WithExposedHeaders("X-Correlation-Id", "Idempotent-Replayed", "Retry-After", "Content-Disposition"));
});

builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(o =>
{
    o.SwaggerDoc("v1", new OpenApiInfo { Title = "ProntoPago API", Version = "1.0.0" });
    o.AddSecurityDefinition("bearerAuth", new OpenApiSecurityScheme
    {
        Type = SecuritySchemeType.Http,
        Scheme = "bearer",
        BearerFormat = "JWT",
    });
});

var app = builder.Build();
built = app;

if (app.Configuration.GetValue<bool>("Dev:EnableHooks") && !app.Environment.IsDevelopment())
{
    throw new InvalidOperationException("Dev:EnableHooks solo puede estar activo con ASPNETCORE_ENVIRONMENT=Development.");
}

// Comando de semilla: dotnet run --project backend/src/ProntoPago.Api -- seed
if (args.Contains("seed"))
{
    using var scope = app.Services.CreateScope();
    var applied = await scope.ServiceProvider.GetRequiredService<DatabaseSeeder>().MigrateAndSeedAsync(CancellationToken.None);
    Console.WriteLine(applied ? "Base migrada y semilla del Anexo A cargada." : "La base ya tenía datos; no se cambió nada.");
    return;
}

app.UseMiddleware<CorrelationMiddleware>();
app.UseMiddleware<ErrorHandlingMiddleware>();
app.UseSwagger(o => o.RouteTemplate = "openapi/{documentName}.json");
app.UseSwaggerUI(o =>
{
    o.RoutePrefix = "docs";
    o.SwaggerEndpoint("/openapi/v1.json", "ProntoPago API v1");
});
app.UseCors();
app.UseAuthentication();
app.UseAuthorization();
app.UseMiddleware<IdempotencyMiddleware>();

app.MapControllers();
app.MapGet("/health", (HttpContext http) => Results.Ok(ApiResponse.Ok(new HealthDto("Healthy"), ErrorWriter.CorrelationOf(http)))).AllowAnonymous();

app.Run();

public partial class Program;
