using System.Collections.Concurrent;
using System.ComponentModel.DataAnnotations;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Testing;
using Npgsql;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;
using ProntoPago.Domain.Errors;
using ProntoPago.Infrastructure.Persistence;

namespace ProntoPago.IntegrationTests;

/// <summary>API en proceso sobre una base PostgreSQL propia (Testcontainers), o compartida con otra instancia, con la semilla del Anexo A y una ruta de escritura de prueba.</summary>
public sealed class TestApp : WebApplicationFactory<Program>
{
    public const string Password = "Test-Password-1";
    public const string SigningKey = "test-signing-key-test-signing-key-0123456789";

    private readonly string _dbName;
    private readonly bool _ownsDatabase;
    private readonly FakeTimeProvider? _fake;
    private readonly Dictionary<string, string?> _extra;
    private readonly Action<IServiceCollection>? _configure;
    private readonly string _environment;

    public TestApp(FakeTimeProvider? fake = null, Dictionary<string, string?>? extra = null, Action<IServiceCollection>? configure = null,
        string environment = "Testing", TestApp? shareDatabaseWith = null)
    {
        _ownsDatabase = shareDatabaseWith is null;
        _dbName = shareDatabaseWith?._dbName ?? "t_" + Guid.NewGuid().ToString("N");
        ConnectionString = shareDatabaseWith?.ConnectionString ?? PostgresServer.CreateDatabase(_dbName);
        _environment = environment;
        _configure = configure;
        _fake = fake;
        _extra = extra ?? [];
        if (_ownsDatabase)
        {
            using var scope = Services.CreateScope();
            scope.ServiceProvider.GetRequiredService<DatabaseSeeder>().MigrateAndSeedAsync(CancellationToken.None).GetAwaiter().GetResult();
        }
    }

    public string ConnectionString { get; }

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
                ["Auth:LoginRateLimit:PermitLimit"] = "1000", // las pruebas inician sesion muchas veces; las del limite lo bajan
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

    public async Task<HttpClient> ClientAsync(string? email = null, string? role = null)
    {
        var client = CreateClient();
        if (email is not null)
        {
            var r = await client.PostAsJsonAsync("/api/v1/auth/login", new { email, password = Password, role });
            r.EnsureSuccessStatusCode();
            var token = (await r.ReadJsonAsync()).GetProperty("accessToken").GetString();
            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        }

        return client;
    }

    public NpgsqlConnection OpenRaw()
    {
        var c = new NpgsqlConnection(ConnectionString);
        c.Open();
        return c;
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        if (_ownsDatabase)
        {
            PostgresServer.RemoveDatabase(_dbName);
        }
    }
}