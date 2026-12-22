using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;
using ProntoPago.Infrastructure.Persistence;

namespace ProntoPago.IntegrationTests;

public sealed class PlatformTests : IDisposable
{
    private readonly TestApp _app = new();

    public void Dispose() => _app.Dispose();

    private static async Task<string> CodeOf(HttpResponseMessage r) =>
        (await r.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("code").GetString()!;

    [Fact]
    public async Task Health_Anonymous_ReturnsHealthyWithCorrelationId()
    {
        var client = await _app.ClientAsync();
        var request = new HttpRequestMessage(HttpMethod.Get, "/health");
        request.Headers.Add("X-Correlation-Id", "abc-123");

        var response = await client.SendAsync(request);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("abc-123", response.Headers.GetValues("X-Correlation-Id").Single());
        Assert.Equal("Healthy", (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("status").GetString());
    }

    [Fact]
    public async Task Login_ValidSupplier_ReturnsTokenWithRoleAndSupplier()
    {
        var client = await _app.ClientAsync();

        var response = await client.PostAsJsonAsync("/api/v1/auth/login", new { email = "proveedor1@demo.test", password = TestApp.Password });
        var json = await response.Content.ReadFromJsonAsync<JsonElement>();

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("SUPPLIER", json.GetProperty("role").GetString());
        Assert.Equal("S-001", json.GetProperty("supplierId").GetString());
        Assert.Equal("Bearer", json.GetProperty("tokenType").GetString());
        Assert.StartsWith("2026-03-02T11:00:00", json.GetProperty("expiresAt").GetString());
    }

    [Fact]
    public async Task Login_WrongPasswordOrUnknownEmail_ReturnIdenticalError()
    {
        var client = await _app.ClientAsync();

        var wrong = await client.PostAsJsonAsync("/api/v1/auth/login", new { email = "proveedor1@demo.test", password = "nope-nope-nope" });
        var unknown = await client.PostAsJsonAsync("/api/v1/auth/login", new { email = "nadie@demo.test", password = "nope-nope-nope" });

        Assert.Equal(HttpStatusCode.Unauthorized, wrong.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, unknown.StatusCode);
        var a = await wrong.Content.ReadFromJsonAsync<JsonElement>();
        var b = await unknown.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(a.GetProperty("code").GetString(), b.GetProperty("code").GetString());
        Assert.Equal(a.GetProperty("message").GetString(), b.GetProperty("message").GetString());
    }

    [Fact]
    public async Task Login_UnknownProperty_ReturnsValidationError()
    {
        var client = await _app.ClientAsync();

        var response = await client.PostAsJsonAsync("/api/v1/auth/login",
            new { email = "proveedor1@demo.test", password = TestApp.Password, role = "OPERATOR" });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("VALIDATION_ERROR", await CodeOf(response));
    }

    [Fact]
    public async Task Login_MissingFields_ReturnsFieldDetail()
    {
        var client = await _app.ClientAsync();

        var response = await client.PostAsJsonAsync("/api/v1/auth/login", new { email = "proveedor1@demo.test" });
        var json = await response.Content.ReadFromJsonAsync<JsonElement>();

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("VALIDATION_ERROR", json.GetProperty("code").GetString());
        Assert.NotEmpty(json.GetProperty("fields").EnumerateArray());
    }

    [Fact]
    public async Task Route_SupplierOnOperatorRoute_Returns403()
    {
        var client = await _app.ClientAsync("proveedor1@demo.test");

        var response = await client.PostAsync("/api/v1/test/ops", new StringContent("", Encoding.UTF8, "application/json"));

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Equal("FORBIDDEN", await CodeOf(response));
    }

    [Fact]
    public async Task Route_TamperedToken_Returns401()
    {
        var client = await _app.ClientAsync("operador@demo.test");
        var token = client.DefaultRequestHeaders.Authorization!.Parameter!;
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token[..^2] + "xx");

        var response = await client.PostAsync("/api/v1/test/ops", new StringContent("", Encoding.UTF8, "application/json"));

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Equal("UNAUTHENTICATED", await CodeOf(response));
    }

    [Fact]
    public async Task Route_Unknown_ReturnsStableNotFound()
    {
        var client = await _app.ClientAsync("proveedor1@demo.test");

        var response = await client.GetAsync("/api/v1/does-not-exist");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal("NOT_FOUND", await CodeOf(response));
    }

    [Fact]
    public async Task Token_AfterBusinessClockAdvances_Returns401()
    {
        var fake = new FakeTimeProvider(DateTimeOffset.Parse("2026-03-02T15:00:00Z"));
        using var app = new TestApp(fake);
        var client = await app.ClientAsync("operador@demo.test");
        HttpRequestMessage Ops(string key)
        {
            var r = new HttpRequestMessage(HttpMethod.Post, "/api/v1/test/ops");
            r.Headers.Add("Idempotency-Key", key);
            return r;
        }

        var ok = await client.SendAsync(Ops("key-before-expiry"));
        fake.Advance(TimeSpan.FromMinutes(61));

        var expired = await client.SendAsync(Ops("key-after-expiry"));

        Assert.Equal(HttpStatusCode.OK, ok.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, expired.StatusCode);
    }

    [Fact]
    public async Task Cors_ListedOrigin_GetsHeadersAndUnlistedDoesNot()
    {
        var client = await _app.ClientAsync();
        HttpRequestMessage Preflight(string origin)
        {
            var r = new HttpRequestMessage(HttpMethod.Options, "/api/v1/auth/login");
            r.Headers.Add("Origin", origin);
            r.Headers.Add("Access-Control-Request-Method", "POST");
            r.Headers.Add("Access-Control-Request-Headers", "idempotency-key");
            return r;
        }

        var listed = await client.SendAsync(Preflight("http://localhost:4200"));
        var other = await client.SendAsync(Preflight("http://evil.example"));

        Assert.Equal("http://localhost:4200", listed.Headers.GetValues("Access-Control-Allow-Origin").Single());
        Assert.False(other.Headers.Contains("Access-Control-Allow-Origin"));
    }

    [Fact]
    public async Task OpenApi_Document_IsPublic()
    {
        var client = await _app.ClientAsync();

        var response = await client.GetAsync("/openapi/v1.json");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("/api/v1/auth/login", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task DevRoutes_DoNotExistWithoutHooks()
    {
        var client = await _app.ClientAsync("operador@demo.test");

        var response = await client.GetAsync("/api/v1/dev/treasury/payments");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public void Startup_HooksEnabledOutsideDevelopment_Fails()
    {
        Assert.ThrowsAny<Exception>(() => new TestApp(extra: new() { ["Dev:EnableHooks"] = "true" }));
    }

    [Fact]
    public async Task Seed_LoadsAnnexA_AndIsIdempotent()
    {
        using var scope = _app.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var seeder = scope.ServiceProvider.GetRequiredService<DatabaseSeeder>();

        var again = await seeder.MigrateAndSeedAsync(CancellationToken.None);

        Assert.False(again);
        Assert.Equal(13, await db.Invoices.CountAsync());
        Assert.Equal(3, await db.Users.CountAsync());
        Assert.Equal(50_000.00m, (await db.Payers.SingleAsync()).Limit);
        Assert.Equal(2_500.50m, (await db.Invoices.SingleAsync(i => i.Id == "INV-002")).Amount);
        Assert.Equal("NEGOTIATED", (await db.Invoices.SingleAsync(i => i.Id == "INV-007")).Status);
        Assert.Equal("BLOCKED", (await db.Invoices.SingleAsync(i => i.Id == "INV-013")).Status);
    }

    [Fact]
    public async Task NewConnection_HasBusyTimeoutAndForeignKeys()
    {
        using var scope = _app.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        await db.Database.OpenConnectionAsync();
        var conn = db.Database.GetDbConnection();

        async Task<long> Pragma(string name)
        {
            await using var cmd = conn.CreateCommand();
            cmd.CommandText = $"PRAGMA {name}";
            return Convert.ToInt64(await cmd.ExecuteScalarAsync());
        }

        Assert.Equal(5000, await Pragma("busy_timeout"));
        Assert.Equal(1, await Pragma("foreign_keys"));
    }

    [Fact]
    public void AuditLog_UpdateAndDelete_AreRejectedByTriggers()
    {
        using var conn = _app.OpenRaw();
        Exec(conn, "INSERT INTO audit_log (kind, actor, occurred_at, correlation_id) VALUES ('STATE_CHANGE','SYSTEM',1,'c')");

        var update = Assert.Throws<SqliteException>(() => Exec(conn, "UPDATE audit_log SET actor = 'X'"));
        var delete = Assert.Throws<SqliteException>(() => Exec(conn, "DELETE FROM audit_log"));

        Assert.Contains("inmutable", update.Message);
        Assert.Contains("inmutable", delete.Message);
    }

    [Fact]
    public void PayerCheck_RejectsNegativeAvailable()
    {
        using var conn = _app.OpenRaw();

        Assert.Throws<SqliteException>(() => Exec(conn, "UPDATE payers SET reserved_cents = 5000001"));
    }

    private static void Exec(SqliteConnection conn, string sql)
    {
        using var cmd = conn.CreateCommand();
        cmd.CommandText = sql;
        cmd.ExecuteNonQuery();
    }
}

