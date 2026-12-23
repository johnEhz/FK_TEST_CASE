using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;
using ProntoPago.Application.Pdf;
using ProntoPago.Application.Ports;
using ProntoPago.Domain.Calendar;
using ProntoPago.Domain.Finance;
using ProntoPago.Domain.Negotiations;
using ProntoPago.Infrastructure.Dev;
using ProntoPago.Infrastructure.Disbursement;
using ProntoPago.Infrastructure.Options;
using ProntoPago.Infrastructure.Pdf;
using ProntoPago.Infrastructure.Treasury;
using ProntoPago.Infrastructure.Persistence;
using ProntoPago.Infrastructure.Security;
using ProntoPago.Infrastructure.Time;

namespace ProntoPago.Infrastructure;

public static class DependencyInjection
{
    /// <summary>La configuración se lee de forma diferida (al resolver), así las pruebas pueden sobrescribirla.</summary>
    public static IServiceCollection AddInfrastructure(this IServiceCollection services)
    {
        services.TryAddSingleton(TimeProvider.System); // reloj del sistema (ADR-004 punto 1)
        services.AddSingleton<IClock, BusinessClock>();

        services.AddOptions<ClockOptions>().BindConfiguration("Clock");
        services.AddOptions<BusinessOptions>().BindConfiguration("Business");
        services.AddOptions<IdempotencyOptions>().BindConfiguration("Idempotency").ValidateDataAnnotations().ValidateOnStart();
        services.AddOptions<AuthOptions>()
            .BindConfiguration("Auth")
            .Configure<IConfiguration>((o, cfg) => o.SigningKey ??= cfg["PRONTOPAGO_JWT_SIGNING_KEY"])
            .ValidateDataAnnotations()
            .ValidateOnStart();
        services.AddSingleton<IValidateOptions<AuthOptions>, AuthOptionsValidator>();
        services.AddOptions<PasswordHashOptions>().BindConfiguration("Auth:Password").ValidateDataAnnotations();
        services.AddOptions<SeedOptions>()
            .BindConfiguration("Seed")
            .Configure<IConfiguration>((o, cfg) => o.Password ??= cfg["PRONTOPAGO_SEED_PASSWORD"]);

        services.AddDbContext<AppDbContext>((sp, o) => o
            .UseNpgsql(sp.GetRequiredService<IConfiguration>().GetConnectionString("Default")));

        services.AddOptions<QuoteOptions>().BindConfiguration("Quote").ValidateDataAnnotations();
        services.AddOptions<PdfOptions>().BindConfiguration("Pdf").ValidateDataAnnotations().ValidateOnStart();
        services.AddSingleton(sp => new PdfExportSettings(sp.GetRequiredService<IOptions<PdfOptions>>().Value.MaxNegotiations));
        services.AddSingleton<INegotiationPdfRenderer, MigraDocNegotiationPdfRenderer>();
        services.AddSingleton(sp =>
            new BusinessCalendar(sp.GetRequiredService<IOptions<BusinessOptions>>().Value.Holidays
                .Select(h => DateOnly.ParseExact(h, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None))));
        services.AddSingleton(sp =>
            new RateTable(sp.GetRequiredService<IOptions<BusinessOptions>>().Value.RateTable
                .Select(t => new RateTier(t.FromDays, t.ToDays, t.Rate))));
        services.AddSingleton(sp =>
            new QuotePolicy(TimeSpan.FromMinutes(sp.GetRequiredService<IOptions<QuoteOptions>>().Value.TtlMinutes)));

        services.AddScoped<IInvoiceStore, EfInvoiceStore>();
        services.AddScoped<INegotiationStore, EfNegotiationStore>();
        services.AddScoped<ICreditStore, EfCreditStore>();
        services.AddScoped<INegotiationOperations, EfNegotiationOperations>();
        services.AddOptions<WorkerOptions>().BindConfiguration("Worker").ValidateDataAnnotations().ValidateOnStart();
        services.AddOptions<TreasuryOptions>().BindConfiguration("Treasury").ValidateDataAnnotations().ValidateOnStart();
        services.AddSingleton<WorkerGate>();
        services.AddScoped<DevSettings>();
        services.AddScoped<SimulatedTreasuryGateway>();
        services.AddScoped<ITreasuryGateway>(sp => sp.GetRequiredService<SimulatedTreasuryGateway>());
        services.AddScoped<DisbursementProcessor>();
        services.AddScoped<DevHooksService>();
        services.AddHostedService<DisbursementWorker>();
        services.AddScoped<DatabaseSeeder>();
        services.AddScoped<IUserStore, EfUserStore>();
        services.AddScoped<EfIdempotencyStore>();
        services.AddScoped<IIdempotencyStore>(sp => sp.GetRequiredService<EfIdempotencyStore>());
        services.AddScoped<IIdempotencyScope, EfIdempotencyScope>();
        services.AddSingleton<IPasswordHasher, Pbkdf2PasswordHasher>();
        services.AddOptions<LoginRateLimitOptions>().BindConfiguration("Auth:LoginRateLimit").ValidateDataAnnotations().ValidateOnStart();
        services.AddSingleton<ILoginRateLimiter, InMemoryLoginRateLimiter>();
        services.AddSingleton<ITokenIssuer, JwtTokenIssuer>();
        return services;
    }
}



