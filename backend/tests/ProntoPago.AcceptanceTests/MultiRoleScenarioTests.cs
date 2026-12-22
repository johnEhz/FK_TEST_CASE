using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace ProntoPago.AcceptanceTests;

/// <summary>AC-125..AC-128 (SUP-23, ADR-021): usuario con dos roles y un solo rol activo por token.</summary>
public sealed class MultiRoleScenarioTests : IDisposable
{
    private readonly AcceptanceApp _app = new();

    public void Dispose() => _app.Dispose();

    private static string[] Roles(Resp r) => r.Json.GetProperty("roles").EnumerateArray().Select(e => e.GetString()!).Order().ToArray();

    [Fact]
    public async Task Ac125_MixedLogin_WithoutRoleDefaultsToSupplier()
    {
        var r = await _app.Anonymous().Send(HttpMethod.Post, "/api/v1/auth/login", new { email = AcceptanceApp.Mixed, password = AcceptanceApp.Password }, null);

        Assert.Equal(HttpStatusCode.OK, r.Status);
        Assert.Equal("SUPPLIER", r.Str("activeRole"));
        Assert.Equal(["OPERATOR", "SUPPLIER"], Roles(r));
        Assert.Equal("S-001", r.Str("supplierId"));
    }

    [Theory]
    [InlineData("SUPPLIER", "S-001")]
    [InlineData("OPERATOR", null)]
    public async Task Ac125_MixedLogin_AskingAHeldRole_ActivatesThatRoleOnly(string role, string? supplierId)
    {
        var r = await _app.Anonymous().Send(HttpMethod.Post, "/api/v1/auth/login",
            new { email = AcceptanceApp.Mixed, password = AcceptanceApp.Password, role }, null);

        Assert.Equal(HttpStatusCode.OK, r.Status);
        Assert.Equal(role, r.Str("activeRole"));
        Assert.Equal(supplierId, r.Json.GetProperty("supplierId").ValueKind == JsonValueKind.String ? r.Str("supplierId") : null);
        var claims = Claims(r.Str("accessToken"));
        Assert.Equal(role, claims.GetProperty("role").GetString()); // un solo rol en el token
        Assert.Equal(supplierId is not null, claims.TryGetProperty("supplier_id", out _)); // el operador no lleva proveedor
    }

    [Theory]
    [InlineData(AcceptanceApp.Supplier1, "OPERATOR")]
    [InlineData(AcceptanceApp.Supplier2, "OPERATOR")]
    [InlineData(AcceptanceApp.Operator, "SUPPLIER")]
    public async Task Ac126_Login_AskingARoleNotHeld_Returns403WithoutToken(string email, string role)
    {
        var r = await _app.Anonymous().Send(HttpMethod.Post, "/api/v1/auth/login", new { email, password = AcceptanceApp.Password, role }, null);

        Assert.Equal(HttpStatusCode.Forbidden, r.Status);
        Assert.Equal("ROLE_NOT_ASSIGNED", r.Code);
        Assert.False(r.Raw.Contains("accessToken", StringComparison.Ordinal));
        Assert.False(string.IsNullOrWhiteSpace(r.Str("correlationId")));
    }

    [Fact]
    public async Task Ac126_Login_WrongPasswordWithAnyRole_Returns401NotTheRoleError()
    {
        // El rol se evalua despues de la credencial: quien no se autentica no aprende los roles de la cuenta (ADR-021 punto 3).
        var r = await _app.Anonymous().Send(HttpMethod.Post, "/api/v1/auth/login",
            new { email = AcceptanceApp.Supplier1, password = "otra-clave-1", role = "OPERATOR" }, null);

        Assert.Equal(HttpStatusCode.Unauthorized, r.Status);
        Assert.Equal("UNAUTHENTICATED", r.Code);
    }

    [Theory]
    [InlineData("ADMIN")]
    [InlineData("supplier")]
    [InlineData("")]
    public async Task Ac126_Login_UnknownRoleValue_Returns400(string role)
    {
        var r = await _app.Anonymous().Send(HttpMethod.Post, "/api/v1/auth/login",
            new { email = AcceptanceApp.Mixed, password = AcceptanceApp.Password, role }, null);

        Assert.Equal(HttpStatusCode.BadRequest, r.Status);
        Assert.Equal("VALIDATION_ERROR", r.Code);
    }

    [Fact]
    public async Task Ac126_SwitchRole_SingleRoleUserToAnotherRole_Returns403AndNoToken()
    {
        var s1 = await _app.LoginAsync(AcceptanceApp.Supplier1);

        var r = await s1.Send(HttpMethod.Post, "/api/v1/auth/switch-role", new { role = "OPERATOR" }, null);

        Assert.Equal(HttpStatusCode.Forbidden, r.Status);
        Assert.Equal("ROLE_NOT_ASSIGNED", r.Code);
        Assert.False(r.Raw.Contains("accessToken", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Ac127_SwitchRole_IssuesNewTokenWithoutIdempotencyKeyAndOldTokenKeepsItsRole()
    {
        var asSupplier = await _app.LoginAsync(AcceptanceApp.Mixed);

        var sw = await asSupplier.Send(HttpMethod.Post, "/api/v1/auth/switch-role", new { role = "OPERATOR" }, null); // sin Idempotency-Key

        Assert.Equal(HttpStatusCode.OK, sw.Status);
        Assert.Equal("OPERATOR", sw.Str("activeRole"));
        Assert.NotEqual(asSupplier.Token, sw.Str("accessToken"));
        Assert.Equal("OPERATOR", Claims(sw.Str("accessToken")).GetProperty("role").GetString());
        // El token anterior sigue siendo de proveedor: ve facturas y no el listado de operador.
        Assert.Equal(HttpStatusCode.OK, (await asSupplier.Get("/api/v1/invoices")).Status);
        var asOperator = new Api(_app.CreateClient(), sw.Str("accessToken"), AcceptanceApp.Mixed);
        Assert.Equal(HttpStatusCode.Forbidden, (await asOperator.Get("/api/v1/invoices")).Status);
        // Y se puede volver a SUPPLIER con el token nuevo.
        var back = await asOperator.Send(HttpMethod.Post, "/api/v1/auth/switch-role", new { role = "SUPPLIER" }, null);
        Assert.Equal("SUPPLIER", back.Str("activeRole"));
        Assert.Equal("S-001", back.Str("supplierId"));
    }

    [Fact]
    public async Task Ac127_SwitchRole_WithoutTokenOrWithUnknownRole_IsRejected()
    {
        var anon = await _app.Anonymous().Send(HttpMethod.Post, "/api/v1/auth/switch-role", new { role = "SUPPLIER" }, null);
        var mixed = await _app.LoginAsync(AcceptanceApp.Mixed);
        var bad = await mixed.Send(HttpMethod.Post, "/api/v1/auth/switch-role", new { role = "ADMIN" }, null);

        Assert.Equal(HttpStatusCode.Unauthorized, anon.Status);
        Assert.Equal(HttpStatusCode.BadRequest, bad.Status);
        Assert.Equal("VALIDATION_ERROR", bad.Code);
    }

    [Fact]
    public async Task Ac128_MixedAsSupplier_SeesOnlyS001AndNoOperatorRoutes()
    {
        var s2 = await _app.LoginAsync(AcceptanceApp.Supplier2);
        var other = await AcceptanceApp.Simulate(s2, "INV-010");
        var mixed = await _app.LoginAsync(AcceptanceApp.Mixed, "SUPPLIER");
        var mine = await AcceptanceApp.Simulate(mixed, "INV-001");

        var invoices = await mixed.Get("/api/v1/invoices?pageSize=100");
        var list = await mixed.Get("/api/v1/negotiations?page=1&pageSize=20");
        var foreign = await mixed.Get($"/api/v1/negotiations/{other}");
        var missing = await mixed.Get("/api/v1/negotiations/NEG-NO-EXISTE");

        Assert.Equal(11, invoices.Meta.GetProperty("totalItems").GetInt32());
        Assert.DoesNotContain(invoices.Json.EnumerateArray(), i => i.GetProperty("id").GetString() is "INV-010" or "INV-011");
        Assert.Equal([mine], list.Json.EnumerateArray().Select(e => e.GetProperty("id").GetString()!).ToArray());
        Assert.Equal(HttpStatusCode.NotFound, foreign.Status); // ES-11: ajena = inexistente
        Assert.Equal(missing.Status, foreign.Status);
        Assert.Equal(missing.Code, foreign.Code);
        Assert.Equal(HttpStatusCode.Forbidden, (await mixed.Post($"/api/v1/negotiations/{mine}/retry")).Status);
        Assert.Equal(HttpStatusCode.Forbidden, (await mixed.Post($"/api/v1/negotiations/{mine}/close")).Status);
    }

    [Fact]
    public async Task Ac128_MixedAsOperator_SeesAllNegotiationsAndNoSupplierRoutes()
    {
        var s1 = await _app.LoginAsync(AcceptanceApp.Supplier1);
        var s2 = await _app.LoginAsync(AcceptanceApp.Supplier2);
        await AcceptanceApp.Simulate(s1, "INV-001");
        var other = await AcceptanceApp.Simulate(s2, "INV-010");
        var op = await _app.LoginAsync(AcceptanceApp.Mixed, "OPERATOR");

        var all = await op.Get("/api/v1/negotiations?page=1&pageSize=20");
        var detail = await op.Get($"/api/v1/negotiations/{other}");
        var credit = await op.Get("/api/v1/credit");

        Assert.Equal(2, all.Meta.GetProperty("totalItems").GetInt32());
        Assert.Equal(HttpStatusCode.OK, detail.Status);
        Assert.Equal(HttpStatusCode.OK, credit.Status);
        Assert.Equal(HttpStatusCode.Forbidden, (await op.Get("/api/v1/invoices")).Status);
        Assert.Equal(HttpStatusCode.Forbidden, (await op.Post("/api/v1/negotiations/simulate", new { invoiceIds = new[] { "INV-001" } })).Status);
        Assert.Equal(0, _app.Scalar("SELECT COUNT(*) FROM negotiations WHERE supplier_id = 'S-001' AND status <> 'QUOTED'"));
    }

    [Fact]
    public async Task Ac128_ClaimsInTheBodyCannotRaiseTheRole()
    {
        // Un SUPPLIER que envia role/supplierId al simular no cambia nada: el cuerpo estricto lo rechaza (RN-19).
        var mixed = await _app.LoginAsync(AcceptanceApp.Mixed, "SUPPLIER");

        var r = await mixed.Send(HttpMethod.Post, "/api/v1/negotiations/simulate", null, Api.NewKey(),
            rawBody: """{ "invoiceIds": ["INV-010"], "supplierId": "S-002" }""");

        Assert.Equal(HttpStatusCode.BadRequest, r.Status);
        Assert.Equal(0, _app.Scalar("SELECT COUNT(*) FROM negotiations"));
    }

    private static JsonElement Claims(string token)
    {
        var payload = token.Split('.')[1].Replace('-', '+').Replace('_', '/');
        payload = payload.PadRight(payload.Length + (4 - payload.Length % 4) % 4, '=');
        return JsonDocument.Parse(Convert.FromBase64String(payload)).RootElement.Clone();
    }
}