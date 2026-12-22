using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace ProntoPago.AcceptanceTests;

/// <summary>
/// Lo que ya existe en release (BE-1) y que sostiene a ES-01..ES-12: semilla del Anexo A, ingreso, estado de salud,
/// cuerpos estrictos y la protección de los ganchos /dev. Estas pruebas se ejecutan hoy.
/// </summary>
public sealed class FoundationTests : IDisposable
{
    private readonly AcceptanceApp _app = new();

    public void Dispose() => _app.Dispose();

    [Fact]
    public void Seed_AnnexA_LoadsPayerSuppliersUsersAndThirteenInvoices()
    {
        Assert.Equal(1, _app.Scalar("SELECT COUNT(*) FROM payers"));
        Assert.Equal(5_000_000, _app.Scalar("SELECT limit_cents FROM payers WHERE id = 'P-001'")); // 50.000,00
        Assert.Equal(0, _app.Scalar("SELECT reserved_cents + used_cents FROM payers"));
        Assert.Equal(2, _app.Scalar("SELECT COUNT(*) FROM suppliers"));
        Assert.Equal(4, _app.Scalar("SELECT COUNT(*) FROM users"));
        Assert.Equal(5, _app.Scalar("SELECT COUNT(*) FROM user_roles")); // ADR-021: mixto tiene SUPPLIER y OPERATOR
        Assert.Equal(13, _app.Scalar("SELECT COUNT(*) FROM invoices"));
        Assert.Equal(11, _app.Scalar("SELECT COUNT(*) FROM invoices WHERE status = 'AVAILABLE'"));
        Assert.Equal(1, _app.Scalar("SELECT COUNT(*) FROM invoices WHERE status = 'NEGOTIATED' AND id = 'INV-007'"));
        Assert.Equal(1, _app.Scalar("SELECT COUNT(*) FROM invoices WHERE status = 'BLOCKED' AND id = 'INV-013'"));
        Assert.Equal(2, _app.Scalar("SELECT COUNT(*) FROM invoices WHERE supplier_id = 'S-002'"));
        Assert.Equal(1_000_000, _app.Scalar("SELECT amount_cents FROM invoices WHERE id = 'INV-001'"));
        Assert.Equal(250_050, _app.Scalar("SELECT amount_cents FROM invoices WHERE id = 'INV-002'"));
        Assert.Equal(20_000, _app.Scalar("SELECT amount_cents FROM invoices WHERE id = 'INV-004'"));
        Assert.Equal(0, _app.Scalar("SELECT COUNT(*) FROM audit_log"));
    }

    [Fact]
    public async Task Health_Anonymous_ReturnsHealthyAndEchoesCorrelationId()
    {
        var client = _app.CreateClient();
        using var request = new HttpRequestMessage(HttpMethod.Get, "/health");
        request.Headers.Add("X-Correlation-Id", "acc-corr-1");

        using var response = await client.SendAsync(request);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("acc-corr-1", response.Headers.GetValues("X-Correlation-Id").Single());
    }

    [Theory]
    [InlineData(AcceptanceApp.Supplier1, "SUPPLIER", "S-001")]
    [InlineData(AcceptanceApp.Supplier2, "SUPPLIER", "S-002")]
    [InlineData(AcceptanceApp.Operator, "OPERATOR", null)]
    public async Task Login_AnnexAUsers_ReturnRoleAndSupplierFromServer(string email, string role, string? supplierId)
    {
        var r = await _app.Anonymous().Send(HttpMethod.Post, "/api/v1/auth/login", new { email, password = AcceptanceApp.Password }, null);

        Assert.Equal(HttpStatusCode.OK, r.Status);
        Assert.Equal("Bearer", r.Str("tokenType"));
        Assert.Equal(role, r.Str("activeRole"));
        Assert.Equal([role], r.Json.GetProperty("roles").EnumerateArray().Select(e => e.GetString()!).ToArray());
        Assert.Equal(supplierId, r.Json.TryGetProperty("supplierId", out var s) && s.ValueKind == JsonValueKind.String ? s.GetString() : null);
        Assert.False(string.IsNullOrWhiteSpace(r.Str("accessToken")));
    }

    [Fact]
    public async Task Login_WrongPasswordAndUnknownUser_ReturnTheSame401WithoutHint()
    {
        var anon = _app.Anonymous();

        var wrong = await anon.Send(HttpMethod.Post, "/api/v1/auth/login", new { email = AcceptanceApp.Supplier1, password = "otra-clave-1" }, null);
        var unknown = await anon.Send(HttpMethod.Post, "/api/v1/auth/login", new { email = "nadie@demo.test", password = "otra-clave-1" }, null);

        Assert.Equal(HttpStatusCode.Unauthorized, wrong.Status);
        Assert.Equal(wrong.Status, unknown.Status);
        Assert.Equal("UNAUTHENTICATED", wrong.Code);
        Assert.Equal(wrong.Code, unknown.Code);
        Assert.Equal(wrong.Str("message"), unknown.Str("message"));
        Assert.False(string.IsNullOrWhiteSpace(wrong.Str("correlationId")));
    }

    [Theory]
    [InlineData("roles")]
    [InlineData("supplierId")]
    [InlineData("amount")]
    public async Task Login_ExtraProperty_Returns400ValidationError(string extra)
    {
        var raw = $$"""{ "email": "{{AcceptanceApp.Supplier1}}", "password": "{{AcceptanceApp.Password}}", "{{extra}}": "OPERATOR" }""";

        var r = await _app.Anonymous().Send(HttpMethod.Post, "/api/v1/auth/login", null, null, rawBody: raw);

        Assert.Equal(HttpStatusCode.BadRequest, r.Status);
        Assert.Equal("VALIDATION_ERROR", r.Code);
        Assert.False(string.IsNullOrWhiteSpace(r.Str("correlationId")));
    }

    [Fact]
    public async Task Login_Token_CarriesRoleAndSupplierClaimsNotTheBody()
    {
        var supplier = await _app.LoginAsync(AcceptanceApp.Supplier2);

        var payload = supplier.Token!.Split('.')[1].Replace('-', '+').Replace('_', '/');
        payload = payload.PadRight(payload.Length + (4 - payload.Length % 4) % 4, '=');
        var claims = JsonDocument.Parse(Convert.FromBase64String(payload)).RootElement;

        Assert.Equal("SUPPLIER", claims.GetProperty("role").GetString());
        Assert.Equal("S-002", claims.GetProperty("supplier_id").GetString());
        Assert.True(claims.TryGetProperty("exp", out _));
    }

    [Fact]
    public void DevHooks_EnabledOutsideDevelopment_RefusesToStart()
    {
        // Ganchos /dev activados con el entorno Testing: la aplicación no debe arrancar (ES de seguridad, ADR-012).
        var ex = Assert.ThrowsAny<Exception>(() =>
        {
            using var app = new AcceptanceApp(devHooks: false, extra: new() { ["Dev:EnableHooks"] = "true" });
        });

        var messages = new List<string>();
        for (var e = ex; e is not null; e = e.InnerException)
        {
            messages.Add(e.Message);
        }

        Assert.Contains(messages, m => m.Contains("Dev:EnableHooks", StringComparison.Ordinal));
    }
}
