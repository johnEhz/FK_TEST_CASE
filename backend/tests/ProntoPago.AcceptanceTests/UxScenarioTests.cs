using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace ProntoPago.AcceptanceTests;

/// <summary>
/// ADR-024: impacto en el cupo calculado por el servidor (creditImpact) y limite de intentos de login (429).
/// Verifica contra la base de datos, no solo contra los codigos HTTP.
/// </summary>
public sealed class CreditImpactScenarioTests : IDisposable
{
    private readonly AcceptanceApp _app = new(devHooks: true);

    public void Dispose() => _app.Dispose();

    private static string Money(JsonElement e, string name) => e.GetProperty(name).GetString()!;

    [Fact]
    public async Task Simulate_ReturnsCreditImpactFromServerBalances_AndReservesNothing()
    {
        var s1 = await _app.LoginAsync(AcceptanceApp.Supplier1);

        var sim = await s1.Post("/api/v1/negotiations/simulate", new { invoiceIds = new[] { "INV-001", "INV-002" } });

        Assert.Equal(HttpStatusCode.Created, sim.Status);
        var impact = sim.Json.GetProperty("creditImpact");
        // RN-12: se reserva la suma del VALOR de las facturas (10.000,00 + 2.500,50), no del neto.
        Assert.Equal("12500.50", Money(impact, "toReserve"));
        var payer = impact.GetProperty("payer");
        Assert.Equal("50000.00", Money(payer, "availableBefore"));
        Assert.Equal("37499.50", Money(payer, "availableAfter"));
        Assert.True(impact.GetProperty("sufficient").GetBoolean());
        // RN-10: simular no reserva nada.
        Assert.Equal(0, _app.Scalar("SELECT reserved_cents + used_cents FROM payers"));
        Assert.Equal(0, _app.Scalar("SELECT COUNT(*) FROM invoices WHERE status = 'RESERVED'"));
    }

    [Fact]
    public async Task Simulate_IgnoresAmountsRatesAndStatesSentByTheClient()
    {
        var s1 = await _app.LoginAsync(AcceptanceApp.Supplier1);

        var sim = await s1.Post("/api/v1/negotiations/simulate", new
        {
            invoiceIds = new[] { "INV-001" },
            amount = "1.00",
            annualRate = "0.01",
            status = "CONFIRMED",
            creditImpact = new { toReserve = "0.01", sufficient = true },
        });

        // O se rechaza o se ignora, pero nunca se usa: el impacto sale del servidor.
        if (sim.Status == HttpStatusCode.Created)
        {
            Assert.Equal("10000.00", Money(sim.Json.GetProperty("creditImpact"), "toReserve"));
            Assert.Equal("QUOTED", sim.Str("status"));
        }
        else
        {
            Assert.Equal(HttpStatusCode.BadRequest, sim.Status);
        }
    }

    [Fact]
    public async Task QuotedDetail_RecomputesImpactOnEachRead_AndConfirmedDetailHasNone()
    {
        var s1 = await _app.LoginAsync(AcceptanceApp.Supplier1);
        var s2 = await _app.LoginAsync(AcceptanceApp.Supplier2);
        var quoted = await AcceptanceApp.Simulate(s1, "INV-002");
        var before = await s1.Get($"/api/v1/negotiations/{quoted}");
        Assert.Equal("50000.00", Money(before.Json.GetProperty("creditImpact").GetProperty("payer"), "availableBefore"));

        // Otro proveedor consume cupo del mismo pagador despues de la cotizacion.
        var other = await AcceptanceApp.Simulate(s2, "INV-010");
        Assert.Equal(HttpStatusCode.OK, (await AcceptanceApp.Confirm(s2, other)).Status);
        var after = await s1.Get($"/api/v1/negotiations/{quoted}");

        var held = _app.Scalar("SELECT reserved_cents FROM payers") / 100m;
        var expectedBefore = (50000m - held).ToString("0.00", System.Globalization.CultureInfo.InvariantCulture);
        Assert.True(held > 0);
        Assert.Equal(expectedBefore, Money(after.Json.GetProperty("creditImpact").GetProperty("payer"), "availableBefore"));

        // Confirmada ya no lleva proyeccion (solo en QUOTED).
        Assert.Equal(HttpStatusCode.OK, (await AcceptanceApp.Confirm(s1, quoted)).Status);
        var confirmed = await s1.Get($"/api/v1/negotiations/{quoted}");
        Assert.True(!confirmed.Json.TryGetProperty("creditImpact", out var ci) || ci.ValueKind == JsonValueKind.Null, confirmed.Raw);
    }

    [Fact]
    public async Task InsufficientQuote_ReportsSufficientFalse_ButOnlyConfirmDecides()
    {
        _app.Scalar("UPDATE payers SET limit_cents = 500000"); // 5.000,00
        var s1 = await _app.LoginAsync(AcceptanceApp.Supplier1);

        var sim = await s1.Post("/api/v1/negotiations/simulate", new { invoiceIds = new[] { "INV-001" } });

        // RN-10: simular no rechaza por cupo; solo informa.
        Assert.Equal(HttpStatusCode.Created, sim.Status);
        var impact = sim.Json.GetProperty("creditImpact");
        Assert.False(impact.GetProperty("sufficient").GetBoolean());
        Assert.Equal("0.00", Money(impact.GetProperty("payer"), "availableAfter")); // ADR-028: nunca negativo
        Assert.Equal("5000.00", Money(impact.GetProperty("payer"), "shortfall"));
        // RN-11/RN-12: confirmar revalida y nunca deja el cupo negativo.
        var confirm = await AcceptanceApp.Confirm(s1, sim.Str("id"));
        Assert.Equal(HttpStatusCode.Conflict, confirm.Status);
        Assert.Equal("INSUFFICIENT_CREDIT", confirm.Code);
        Assert.Equal(0, _app.Scalar("SELECT reserved_cents + used_cents FROM payers"));
        Assert.Equal(0, _app.Scalar("SELECT COUNT(*) FROM invoices WHERE status = 'RESERVED'"));
    }

    [Fact]
    public async Task ConfirmRejectedForCredit_CanBeRetriedWithANewKeyAfterTopUp_AndTheSameKeyReplaysTheStoredError()
    {
        var s1 = await _app.LoginAsync(AcceptanceApp.Supplier1);
        var id = await AcceptanceApp.Simulate(s1, "INV-003");
        _app.Scalar("UPDATE payers SET limit_cents = reserved_cents + used_cents + 100");
        var key = Api.NewKey("confirm");

        var first = await AcceptanceApp.Confirm(s1, id, key);
        _app.Scalar("UPDATE payers SET limit_cents = 5000000");
        var sameKey = await AcceptanceApp.Confirm(s1, id, key);
        var newKey = await AcceptanceApp.Confirm(s1, id, Api.NewKey("confirm"));

        Assert.Equal(HttpStatusCode.Conflict, first.Status);
        Assert.Equal("INSUFFICIENT_CREDIT", first.Code);
        // RN-18: misma clave y mismo contenido repite la respuesta guardada, aunque el cupo ya alcance. El frontend debe usar clave nueva (DEF-UX-01).
        Assert.Equal(HttpStatusCode.Conflict, sameKey.Status);
        Assert.Equal("INSUFFICIENT_CREDIT", sameKey.Code);
        Assert.Equal(HttpStatusCode.OK, newKey.Status);
        Assert.Equal(1, _app.Scalar("SELECT COUNT(*) FROM negotiations WHERE status IN ('CONFIRMED','DISBURSING','DISBURSED')"));
    }

    [Fact]
    public async Task SupplierLimit_AddsSupplierProjection_AndOtherSupplierCannotReadTheQuote()
    {
        _app.Scalar("UPDATE suppliers SET limit_cents = 800000 WHERE id = 'S-001'"); // 8.000,00
        var s1 = await _app.LoginAsync(AcceptanceApp.Supplier1);
        var s2 = await _app.LoginAsync(AcceptanceApp.Supplier2);

        var sim = await s1.Post("/api/v1/negotiations/simulate", new { invoiceIds = new[] { "INV-001" } });

        var supplier = sim.Json.GetProperty("creditImpact").GetProperty("supplier");
        Assert.Equal("8000.00", Money(supplier, "limit"));
        Assert.Equal("0.00", Money(supplier, "availableAfter")); // ADR-028: nunca negativo
        Assert.Equal("2000.00", Money(supplier, "shortfall"));
        Assert.False(sim.Json.GetProperty("creditImpact").GetProperty("sufficient").GetBoolean());
        // ES-11: un recurso ajeno responde igual que uno inexistente.
        var foreign = await s2.Get($"/api/v1/negotiations/{sim.Str("id")}");
        var missing = await s2.Get($"/api/v1/negotiations/{Guid.NewGuid():D}");
        Assert.Equal(HttpStatusCode.NotFound, foreign.Status);
        Assert.Equal(missing.Status, foreign.Status);
        Assert.Equal(missing.Code, foreign.Code);
        Assert.DoesNotContain("creditImpact", foreign.Raw);
    }
}

public sealed class LoginRateLimitScenarioTests
{
    private static Dictionary<string, string?> Limit(int permits) => new()
    {
        ["Auth:LoginRateLimit:PermitLimit"] = permits.ToString(),
        ["Auth:LoginRateLimit:WindowSeconds"] = "60",
    };

    private static Task<HttpResponseMessage> Login(HttpClient http, string email, string password) =>
        http.PostAsJsonAsync("/api/v1/auth/login", new { email, password });

    [Fact]
    public async Task ExceedingTheLimit_Returns429WithRetryAfterAndCorrelationId_EvenWithTheRightPassword()
    {
        using var app = new AcceptanceApp(extra: Limit(3));
        var http = app.CreateClient();

        for (var i = 0; i < 3; i++)
        {
            Assert.Equal(HttpStatusCode.Unauthorized, (await Login(http, AcceptanceApp.Supplier1, "wrong-password-" + i)).StatusCode);
        }

        // Cuarto intento: limitado antes de mirar la clave, aunque sea la correcta.
        var blocked = await Login(http, AcceptanceApp.Supplier1, AcceptanceApp.Password);

        Assert.Equal(HttpStatusCode.TooManyRequests, blocked.StatusCode);
        Assert.True(blocked.Headers.RetryAfter?.Delta is { } wait && wait.TotalSeconds is >= 1 and <= 60, "Retry-After entre 1 y 60 s");
        var body = await blocked.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("TOO_MANY_ATTEMPTS", body.GetProperty("code").GetString());
        Assert.False(string.IsNullOrWhiteSpace(body.GetProperty("correlationId").GetString()));
        Assert.DoesNotContain("token", body.ToString(), StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task UnknownAndKnownEmails_AreCountedAndAnsweredTheSame()
    {
        using var app = new AcceptanceApp(extra: Limit(2));
        var http = app.CreateClient();

        var known = await Login(http, AcceptanceApp.Supplier1, "bad-password-1");
        var unknown = await Login(http, "no-existe@demo.test", "bad-password-1");

        Assert.Equal(HttpStatusCode.Unauthorized, known.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, unknown.StatusCode);
        var a = await known.Content.ReadFromJsonAsync<JsonElement>();
        var b = await unknown.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(a.GetProperty("code").GetString(), b.GetProperty("code").GetString());
        Assert.Equal(a.GetProperty("message").GetString(), b.GetProperty("message").GetString());

        // El correo inexistente tambien se limita: tras 3 intentos con el mismo correo, 429 igual que uno real.
        await Login(http, "no-existe@demo.test", "bad-password-2");
        var third = await Login(http, "no-existe@demo.test", "bad-password-3");
        Assert.Equal(HttpStatusCode.TooManyRequests, third.StatusCode);
        // El correo se normaliza: mayusculas y espacios no evitan el limite.
        Assert.Equal(HttpStatusCode.TooManyRequests, (await Login(http, "  NO-EXISTE@demo.test ", "bad-password-4")).StatusCode);
    }

    [Fact]
    public async Task ABurstOfParallelBadLogins_NeverLetsMoreThanTheLimitReachThePasswordCheck()
    {
        using var app = new AcceptanceApp(extra: Limit(5));
        var http = app.CreateClient();

        var results = await Task.WhenAll(Enumerable.Range(0, 40).Select(i => Login(http, AcceptanceApp.Supplier2, "bad-password-" + i)));

        Assert.Equal(5, results.Count(r => r.StatusCode == HttpStatusCode.Unauthorized));
        Assert.Equal(35, results.Count(r => r.StatusCode == HttpStatusCode.TooManyRequests));
        Assert.DoesNotContain(results, r => r.StatusCode == HttpStatusCode.OK);
    }
}
