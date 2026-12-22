using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace ProntoPago.IntegrationTests;

/// <summary>ADR-021, AC-125..AC-128: usuarios con varios roles y un solo rol activo por token.</summary>
public sealed class MultiRoleTests : IDisposable
{
    private const string Mixed = "mixto@demo.test";
    private readonly TestApp _app = new();

    public void Dispose() => _app.Dispose();

    private static async Task<JsonElement> Login(HttpClient client, string email, string? role = null)
    {
        var response = await client.PostAsJsonAsync("/api/v1/auth/login", new { email, password = TestApp.Password, role });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await response.ReadJsonAsync();
    }

    private static JwtSecurityToken Parse(JsonElement login) => new JwtSecurityTokenHandler().ReadJwtToken(login.GetProperty("accessToken").GetString());

    private static string[] Roles(JsonElement login) => login.GetProperty("roles").EnumerateArray().Select(r => r.GetString()!).ToArray();

    private static async Task<string> CodeOf(HttpResponseMessage r) => (await r.ReadRawAsync()).GetProperty("code").GetString()!;

    private static async Task<HttpResponseMessage> Put(HttpClient client, string url, object body)
    {
        var request = new HttpRequestMessage(HttpMethod.Put, url) { Content = JsonContent.Create(body) };
        request.Headers.Add("Idempotency-Key", "key-" + Guid.NewGuid().ToString("N"));
        return await client.SendAsync(request);
    }

    private long Scalar(string sql)
    {
        using var conn = _app.OpenRaw();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = sql;
        return Convert.ToInt64(cmd.ExecuteScalar());
    }

    [Fact]
    public async Task Login_SingleRoleWithoutRole_UsesThatRole()
    {
        var login = await Login(_app.CreateClient(), "operador@demo.test");

        Assert.Equal("OPERATOR", login.GetProperty("activeRole").GetString());
        Assert.Equal(["OPERATOR"], Roles(login));
        Assert.Equal(JsonValueKind.Null, login.GetProperty("supplierId").ValueKind);
        Assert.Null(Parse(login).Claims.FirstOrDefault(c => c.Type == "supplier_id"));
    }

    [Fact]
    public async Task Login_MixedWithoutRole_DefaultsToSupplier()
    {
        var login = await Login(_app.CreateClient(), Mixed);
        var jwt = Parse(login);

        Assert.Equal("SUPPLIER", login.GetProperty("activeRole").GetString());
        Assert.Equal(["SUPPLIER", "OPERATOR"], Roles(login));
        Assert.Equal("S-001", login.GetProperty("supplierId").GetString());
        Assert.Equal("SUPPLIER", Assert.Single(jwt.Claims, c => c.Type == "role").Value);
        Assert.Equal("S-001", Assert.Single(jwt.Claims, c => c.Type == "supplier_id").Value);
        Assert.DoesNotContain(jwt.Claims, c => c.Type == "roles");
    }

    [Fact]
    public async Task Login_MixedAsOperator_TokenHasNoSupplier()
    {
        var login = await Login(_app.CreateClient(), Mixed, "OPERATOR");
        var jwt = Parse(login);

        Assert.Equal("OPERATOR", login.GetProperty("activeRole").GetString());
        Assert.Equal(JsonValueKind.Null, login.GetProperty("supplierId").ValueKind);
        Assert.Equal("OPERATOR", Assert.Single(jwt.Claims, c => c.Type == "role").Value);
        Assert.DoesNotContain(jwt.Claims, c => c.Type == "supplier_id");
    }

    [Fact]
    public async Task Login_RoleNotAssigned_Returns403AfterCredential()
    {
        var client = _app.CreateClient();

        var notAssigned = await client.PostAsJsonAsync("/api/v1/auth/login", new { email = "proveedor1@demo.test", password = TestApp.Password, role = "OPERATOR" });
        var badCredential = await client.PostAsJsonAsync("/api/v1/auth/login", new { email = "proveedor1@demo.test", password = "no-no-no-no", role = "ADMIN" });
        var badWithoutRole = await client.PostAsJsonAsync("/api/v1/auth/login", new { email = "proveedor1@demo.test", password = "no-no-no-no" });
        var invalidRole = await client.PostAsJsonAsync("/api/v1/auth/login", new { email = Mixed, password = TestApp.Password, role = "ADMIN" });

        Assert.Equal(HttpStatusCode.Forbidden, notAssigned.StatusCode);
        Assert.Equal("ROLE_NOT_ASSIGNED", await CodeOf(notAssigned));
        Assert.Equal(HttpStatusCode.Unauthorized, badCredential.StatusCode);
        Assert.Equal(Strip(await badWithoutRole.Content.ReadAsStringAsync()), Strip(await badCredential.Content.ReadAsStringAsync()));
        Assert.Equal(HttpStatusCode.BadRequest, invalidRole.StatusCode);
        Assert.Equal("VALIDATION_ERROR", await CodeOf(invalidRole));
    }

    // Quita el correlationId para comparar cuerpos de error.
    private static string Strip(string body)
    {
        var node = System.Text.Json.Nodes.JsonNode.Parse(body)!.AsObject();
        node.Remove("correlationId");
        return node.ToJsonString();
    }

    [Fact]
    public async Task SwitchRole_WithoutToken_Returns401()
    {
        var response = await _app.CreateClient().PostAsJsonAsync("/api/v1/auth/switch-role", new { role = "OPERATOR" });

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Equal("UNAUTHENTICATED", await CodeOf(response));
    }

    [Fact]
    public async Task SwitchRole_MixedUser_ChangesPermissionsBetweenRoles()
    {
        var supplier = await _app.ClientAsync(Mixed);
        var denied = await Put(supplier, "/api/v1/suppliers/S-001/credit-limit", new { limit = "20000.00" });

        var switched = await supplier.PostAsJsonAsync("/api/v1/auth/switch-role", new { role = "OPERATOR" });
        var login = await switched.ReadJsonAsync();
        var asOperator = _app.CreateClient();
        asOperator.DefaultRequestHeaders.Authorization = new("Bearer", login.GetProperty("accessToken").GetString());
        var allowed = await Put(asOperator, "/api/v1/suppliers/S-001/credit-limit", new { limit = "20000.00" });

        var back = await asOperator.PostAsJsonAsync("/api/v1/auth/switch-role", new { role = "SUPPLIER" });
        var backLogin = await back.ReadJsonAsync();

        Assert.Equal(HttpStatusCode.Forbidden, denied.StatusCode);
        Assert.Equal(HttpStatusCode.OK, switched.StatusCode);
        Assert.Equal("OPERATOR", login.GetProperty("activeRole").GetString());
        Assert.Equal(["SUPPLIER", "OPERATOR"], Roles(login));
        Assert.Equal(HttpStatusCode.OK, allowed.StatusCode);
        Assert.Equal("SUPPLIER", backLogin.GetProperty("activeRole").GetString());
        Assert.Equal("S-001", backLogin.GetProperty("supplierId").GetString());
        Assert.NotEqual(Parse(login).Id, Parse(backLogin).Id); // jti propio en cada emision
    }

    [Fact]
    public async Task SwitchRole_RoleNotAssigned_Returns403_AndSameRoleIsValid()
    {
        var supplier = await _app.ClientAsync("proveedor1@demo.test");

        var notAssigned = await supplier.PostAsJsonAsync("/api/v1/auth/switch-role", new { role = "OPERATOR" });
        var same = await supplier.PostAsJsonAsync("/api/v1/auth/switch-role", new { role = "SUPPLIER" });
        var invalid = await supplier.PostAsJsonAsync("/api/v1/auth/switch-role", new { role = "ADMIN" });

        Assert.Equal(HttpStatusCode.Forbidden, notAssigned.StatusCode);
        Assert.Equal("ROLE_NOT_ASSIGNED", await CodeOf(notAssigned));
        Assert.Equal(HttpStatusCode.OK, same.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
    }

    [Fact]
    public async Task SwitchRole_NeedsNoIdempotencyKey_AndStoresNoToken()
    {
        var client = await _app.ClientAsync(Mixed);

        var response = await client.PostAsJsonAsync("/api/v1/auth/switch-role", new { role = "OPERATOR" });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(0, Scalar("SELECT COUNT(*) FROM idempotency_keys"));
    }

    [Fact]
    public async Task MixedAsSupplier_SeesOnlyOwnData_AndNoOperatorRoutes()
    {
        var other = await _app.ClientAsync("proveedor2@demo.test");
        var simulate = new HttpRequestMessage(HttpMethod.Post, "/api/v1/negotiations/simulate") { Content = JsonContent.Create(new { invoiceIds = new[] { "INV-010" } }) };
        simulate.Headers.Add("Idempotency-Key", "key-" + Guid.NewGuid().ToString("N"));
        var created = await other.SendAsync(simulate);
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var foreignId = (await created.ReadJsonAsync()).GetProperty("id").GetString();

        var asSupplier = await _app.ClientAsync(Mixed, "SUPPLIER");
        var list = await asSupplier.GetAsync("/api/v1/negotiations");
        var foreign = await asSupplier.GetAsync($"/api/v1/negotiations/{foreignId}");
        var missing = await asSupplier.GetAsync($"/api/v1/negotiations/{Guid.NewGuid()}");
        var operatorRoute = await asSupplier.PostAsync("/api/v1/test/ops", null);
        var asOperator = await _app.ClientAsync(Mixed, "OPERATOR");
        var operatorList = await asOperator.GetAsync("/api/v1/negotiations");
        var invoices = await asOperator.GetAsync("/api/v1/invoices");

        Assert.Empty((await list.ReadJsonAsync()).EnumerateArray());
        Assert.Equal(HttpStatusCode.NotFound, foreign.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);
        Assert.Equal(Strip(await missing.Content.ReadAsStringAsync()), Strip(await foreign.Content.ReadAsStringAsync()));
        Assert.Equal(HttpStatusCode.Forbidden, operatorRoute.StatusCode);
        Assert.Single((await operatorList.ReadJsonAsync()).EnumerateArray());
        Assert.Equal(HttpStatusCode.Forbidden, invoices.StatusCode); // rutas de proveedor: no con rol activo OPERATOR
    }

    [Fact]
    public void Seed_CreatesMixedUserWithTwoRoles_AndAnnexAUsersWithOne()
    {
        Assert.Equal(4, Scalar("SELECT COUNT(*) FROM users"));
        Assert.Equal(5, Scalar("SELECT COUNT(*) FROM user_roles"));
        Assert.Equal(2, Scalar("SELECT COUNT(*) FROM user_roles WHERE user_id = (SELECT id FROM users WHERE email = 'mixto@demo.test')"));
        Assert.Equal(1, Scalar("SELECT COUNT(*) FROM users WHERE email = 'mixto@demo.test' AND supplier_id = 'S-001'"));
    }

    [Fact]
    public async Task DemoUsers_OnlyInDevelopmentWithFlag_AndNeverExposesSecrets()
    {
        using var dev = new TestApp(extra: new() { ["Dev:EnableHooks"] = "true" }, environment: "Development");
        using var noFlag = new TestApp(extra: new() { ["Dev:EnableHooks"] = "false" }, environment: "Development");
        var response = await dev.CreateClient().GetAsync("/api/v1/auth/demo-users");
        var raw = await response.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var users = (await response.ReadJsonAsync()).EnumerateArray().ToList();
        Assert.Equal(["mixto@demo.test", "operador@demo.test", "proveedor1@demo.test", "proveedor2@demo.test"], users.Select(u => u.GetProperty("email").GetString()));
        var mixed = users[0];
        Assert.Equal(["SUPPLIER", "OPERATOR"], mixed.GetProperty("roles").EnumerateArray().Select(r => r.GetString()));
        Assert.Equal("S-001", mixed.GetProperty("supplierId").GetString());
        Assert.DoesNotContain("password", raw, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("hash", raw, StringComparison.OrdinalIgnoreCase);
        // Como /dev: una ruta que no existe responde 404 a un llamador autenticado (sin token, el fallback de autorizacion da 401 a toda ruta).
        var noFlagClient = await noFlag.ClientAsync("operador@demo.test");
        Assert.Equal(HttpStatusCode.NotFound, (await noFlagClient.GetAsync("/api/v1/auth/demo-users")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await (await _app.ClientAsync("operador@demo.test")).GetAsync("/api/v1/auth/demo-users")).StatusCode);
        Assert.DoesNotContain("/auth/demo-users", await noFlagClient.GetStringAsync("/openapi/v1.json"));
    }
}