using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Npgsql;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using ProntoPago.Infrastructure.Persistence;

namespace ProntoPago.AcceptanceTests;

/// <summary>Motivos de omisión. Una prueba omitida nombra el ítem que falta; nunca queda un Skip sin motivo.</summary>
public static class Pending
{
    /// <summary>Cuerpo de las pruebas que aún no se pueden escribir contra un puerto inexistente: falla si alguien quita el Skip sin implementarla.</summary>
    public static Task NotImplemented(string what) =>
        throw new Xunit.Sdk.XunitException("Prueba sin implementar: " + what);
}

public sealed record Resp(HttpStatusCode Status, JsonElement Root, string Raw, HttpResponseHeaders Headers)
{
    /// <summary>Cuerpo de negocio. En éxito es "data" del sobre ADR-020; en error (sin sobre) es la raíz.</summary>
    public JsonElement Json => Root.ValueKind == JsonValueKind.Object && Root.TryGetProperty("data", out var d) ? d : Root;

    /// <summary>"meta" del sobre (correlationId, paginación, valueDate). Vacío si la respuesta no tiene sobre.</summary>
    public JsonElement Meta => Root.ValueKind == JsonValueKind.Object && Root.TryGetProperty("meta", out var m) ? m : default;

    public string Code => Json.GetProperty("code").GetString()!;

    public string Str(string name) => Json.GetProperty(name).GetString()!;

    public string Context(string name) => Json.GetProperty("context").GetProperty(name).GetString()!;
}

/// <summary>Cliente HTTP con el token de un usuario. Todas las llamadas son de caja negra contra el contrato.</summary>
public sealed class Api(HttpClient http, string? token, string? userEmail)
{
    public string? Token { get; } = token;

    public string? Email { get; } = userEmail;

    public static string NewKey(string tag = "acc") => $"{tag}-{Guid.NewGuid():N}";

    public Task<Resp> Get(string path) => Send(HttpMethod.Get, path, null, null);

    public Task<Resp> Post(string path, object? body = null, string? key = null) => Send(HttpMethod.Post, path, body, key ?? NewKey());

    public Task<Resp> Put(string path, object? body = null, string? key = null) => Send(HttpMethod.Put, path, body, key ?? NewKey());

    /// <summary>Sin Idempotency-Key cuando key es null y el método escribe: úselo solo para probar el rechazo.</summary>
    public async Task<Resp> Send(HttpMethod method, string path, object? body, string? key, string? rawBody = null,
        string? bearerOverride = null)
    {
        using var request = new HttpRequestMessage(method, path);
        var bearer = bearerOverride ?? Token;
        if (bearer is not null)
        {
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", bearer);
        }

        if (key is not null)
        {
            request.Headers.Add("Idempotency-Key", key);
        }

        if (rawBody is not null)
        {
            request.Content = new StringContent(rawBody, Encoding.UTF8, "application/json");
        }
        else if (body is not null)
        {
            request.Content = JsonContent.Create(body);
        }

        using var response = await http.SendAsync(request);
        var raw = await response.Content.ReadAsStringAsync();
        var json = string.IsNullOrWhiteSpace(raw) ? default : JsonDocument.Parse(raw).RootElement.Clone();
        return new Resp(response.StatusCode, json, raw, response.Headers);
    }
}

/// <summary>API en proceso con PostgreSQL propia (Testcontainers, ADR-019), semilla del Anexo A y reloj fijo 2026-03-02T10:00:00-05:00.</summary>
public sealed class AcceptanceApp : WebApplicationFactory<Program>
{
    public const string Password = "Acceptance-Pass-1";
    public const string SigningKey = "acceptance-signing-key-acceptance-0123456789";
    public const string Supplier1 = "proveedor1@demo.test";
    public const string Supplier2 = "proveedor2@demo.test";
    public const string Operator = "operador@demo.test";
    public const string Mixed = "mixto@demo.test";
    public const string RefClock = "2026-03-02T10:00:00-05:00";

    private readonly string _dbName = "acc_" + Guid.NewGuid().ToString("N");
    private readonly string _connection;
    private readonly bool _hooks;
    private readonly Dictionary<string, string?> _extra;

    /// <param name="devHooks">true: entorno Development con Dev:EnableHooks (los ganchos /dev del contrato). false: entorno Testing sin ganchos.</param>
    public AcceptanceApp(bool devHooks = false, Dictionary<string, string?>? extra = null)
    {
        _hooks = devHooks;
        _connection = PostgresServer.CreateDatabase(_dbName);
        _extra = extra ?? [];
        using var scope = Services.CreateScope();
        scope.ServiceProvider.GetRequiredService<DatabaseSeeder>().MigrateAndSeedAsync(CancellationToken.None)
            .GetAwaiter().GetResult();
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment(_hooks ? "Development" : "Testing");
        builder.ConfigureAppConfiguration((_, cfg) =>
        {
            var values = new Dictionary<string, string?>
            {
                ["ConnectionStrings:Default"] = _connection,
                ["Auth:SigningKey"] = SigningKey,
                ["Auth:Password:Iterations"] = "1000",
                // Las pruebas ingresan muchas veces con el mismo correo; el limite de ADR-024 (5/min) se sube aqui y se prueba aparte con extra.
                ["Auth:LoginRateLimit:PermitLimit"] = "1000",
                ["Seed:Password"] = Password,
                ["Clock:Mode"] = "Frozen",
                ["Clock:Instant"] = RefClock,
                ["Dev:EnableHooks"] = _hooks ? "true" : "false",
                ["Cors:AllowedOrigins:0"] = "http://localhost:4200",
            };
            foreach (var (k, v) in _extra)
            {
                values[k] = v;
            }

            cfg.AddInMemoryCollection(values);
        });
    }

    public async Task<Api> LoginAsync(string email, string? role = null)
    {
        var http = CreateClient();
        var r = await http.PostAsJsonAsync("/api/v1/auth/login", new { email, password = Password, role });
        r.EnsureSuccessStatusCode();
        var token = (await r.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("data").GetProperty("accessToken").GetString();
        return new Api(http, token, email);
    }

    public Api Anonymous() => new(CreateClient(), null, null);

    public long Scalar(string sql)
    {
        using var conn = new NpgsqlConnection(_connection);
        conn.Open();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = sql;
        return Convert.ToInt64(cmd.ExecuteScalar() ?? 0L);
    }

    /// <summary>Espera a que la negociación llegue a un estado. Falla con el último estado visto.</summary>
    public static async Task<Resp> WaitForStatus(Api api, string negotiationId, string status, TimeSpan? timeout = null)
    {
        var deadline = DateTime.UtcNow + (timeout ?? TimeSpan.FromSeconds(60));
        Resp last;
        do
        {
            last = await api.Get($"/api/v1/negotiations/{negotiationId}");
            if (last.Status == HttpStatusCode.OK && last.Str("status") == status)
            {
                return last;
            }

            await Task.Delay(200);
        }
        while (DateTime.UtcNow < deadline);

        throw new Xunit.Sdk.XunitException(
            $"La negociación {negotiationId} no llegó a {status}. Último: {last.Status} {last.Raw}");
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        PostgresServer.RemoveDatabase(_dbName);
    }

    // Atajos de escenarios con los ganchos /dev del contrato.
    public static Task<Resp> SetClock(Api op, string instant) =>
        op.Put("/api/v1/dev/clock", new { mode = "Frozen", instant });

    public static Task<Resp> SetTreasury(Api op, string mode, int? transientFailures = null) =>
        op.Put("/api/v1/dev/treasury", transientFailures is null ? new { mode } : new { mode, transientFailures });

    public static async Task<string> Simulate(Api supplier, params string[] invoiceIds)
    {
        var r = await supplier.Post("/api/v1/negotiations/simulate", new { invoiceIds });
        Assert.Equal(HttpStatusCode.Created, r.Status);
        return r.Str("id");
    }

    public static Task<Resp> Confirm(Api supplier, string id, string? key = null) =>
        supplier.Post($"/api/v1/negotiations/{id}/confirm", null, key);

    public static decimal Dec(JsonElement e, string name) =>
        decimal.Parse(e.GetProperty(name).GetString()!, System.Globalization.CultureInfo.InvariantCulture);
}
