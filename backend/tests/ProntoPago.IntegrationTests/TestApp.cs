using System.Collections.Concurrent;
using System.ComponentModel.DataAnnotations;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;
using ProntoPago.Domain.Errors;
using ProntoPago.Infrastructure.Persistence;

namespace ProntoPago.IntegrationTests;

/// <summary>API en proceso sobre un archivo SQLite temporal, con la semilla del Anexo A y una ruta de escritura de prueba.</summary>
public sealed class TestApp : WebApplicationFactory<Program>
{
    public const string Password = "Test-Password-1";
    public const string SigningKey = "test-signing-key-test-signing-key-0123456789";

    private readonly string _dbPath = Path.Combine(Path.GetTempPath(), $"prontopago-test-{Guid.NewGuid():N}.db");
    private readonly FakeTimeProvider? _fake;
    private readonly Dictionary<string, string?> _extra;
    private readonly Action<IServiceCollection>? _configure;
    private readonly string _environment;

    public TestApp(FakeTimeProvider? fake = null, Dictionary<string, string?>? extra = null, Action<IServiceCollection>? configure = null,
        string environment = "Testing")
    {
        _environment = environment;
        _configure = configure;
        _fake = fake;
        _extra = extra ?? [];
        using var scope = Services.CreateScope();
        scope.ServiceProvider.GetRequiredService<DatabaseSeeder>().MigrateAndSeedAsync(CancellationToken.None).GetAwaiter().GetResult();
    }

    public string ConnectionString => $"Data Source={_dbPath}";

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment(_environment);
        builder.ConfigureAppConfiguration((_, cfg) =>
        {
            var values = new Dictionary<string, string?>
            {
                ["ConnectionStrings:Default"] = ConnectionString,
                ["Auth:SigningKey"] = SigningKey,
                ["Auth:Password:Iterations"] = "1000",
                ["Seed:Password"] = Password,
                ["Clock:Mode"] = _fake is null ? "Frozen" : "Running",
                ["Clock:Instant"] = "2026-03-02T10:00:00-05:00",
                ["Cors:AllowedOrigins:0"] = "http://localhost:4200",
                ["Worker:Enabled"] = "false", // las pruebas de desembolso lo activan; el resto observa CONFIRMED
                ["Worker:PollMilliseconds"] = "20",
            };
            foreach (var (k, v) in _extra)
            {
                values[k] = v;
            }

            cfg.AddInMemoryCollection(values);
        });
        builder.ConfigureServices(s =>
        {
            if (_fake is not null)
            {
                s.AddSingleton<TimeProvider>(_fake);
            }

            s.AddControllers().AddApplicationPart(typeof(TestEchoController).Assembly);
            _configure?.Invoke(s);
        });
    }

    public async Task<HttpClient> ClientAsync(string? email = null)
    {
        var client = CreateClient();
        if (email is not null)
        {
            var r = await client.PostAsJsonAsync("/api/v1/auth/login", new { email, password = Password });
            r.EnsureSuccessStatusCode();
            var token = (await r.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("accessToken").GetString();
            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        }

        return client;
    }

    public SqliteConnection OpenRaw()
    {
        var c = new SqliteConnection(ConnectionString);
        c.Open();
        return c;
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        SqliteConnection.ClearAllPools();
        foreach (var f in new[] { _dbPath, _dbPath + "-wal", _dbPath + "-shm" })
        {
            try { File.Delete(f); } catch (IOException) { }
        }
    }
}

public sealed record EchoRequest([Required] string Name);

/// <summary>Escritura de prueba bajo /api/v1 para ejercitar el middleware de idempotencia. Cuenta cuántas veces se ejecuta el efecto.</summary>
[ApiController]
[Route("api/v1/test")]
public sealed class TestEchoController : ControllerBase
{
    public static readonly ConcurrentDictionary<string, int> Effects = new();

    [HttpPost("echo")]
    [Authorize]
    public async Task<IActionResult> Echo(EchoRequest request)
    {
        if (int.TryParse(Request.Headers["X-Delay-Ms"], out var delay))
        {
            await Task.Delay(delay);
        }

        if (request.Name.StartsWith("conflict", StringComparison.Ordinal))
        {
            Effects.AddOrUpdate(request.Name, 1, (_, n) => n + 1);
            throw new ProntoPagoException(ErrorCode.TransitionNotAllowed, "No permitido.");
        }

        if (request.Name.StartsWith("boom", StringComparison.Ordinal))
        {
            throw new InvalidOperationException("detalle interno que no debe filtrarse");
        }

        var count = Effects.AddOrUpdate(request.Name, 1, (_, n) => n + 1);
        return Ok(new { name = request.Name, count });
    }

    [HttpPost("echo2")]
    [Authorize]
    public IActionResult Echo2() => Ok(new { second = true });

    [HttpPost("ops")]
    [Authorize(Roles = "OPERATOR")]
    public IActionResult Ops() => Ok(new { ok = true });
}



