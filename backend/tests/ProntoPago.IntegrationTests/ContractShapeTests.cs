using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace ProntoPago.IntegrationTests;

/// <summary>ADR-020: las 17 operaciones de docs/api/openapi.yaml responden con la forma exacta del contrato ({ data, meta } en los éxitos con cuerpo).</summary>
public sealed class ContractShapeTests : DisbursementHarness
{
    private readonly OpenApiSpec _spec = OpenApiSpec.Load();
    private readonly HashSet<string> _covered = [];

    private async Task<string> Expect(HttpResponseMessage response, string method, string template, HttpStatusCode status)
    {
        var body = await response.Content.ReadAsStringAsync();
        Assert.Equal(status, response.StatusCode);
        Assert.Empty(_spec.Check(method, template, (int)status, body));
        _covered.Add($"{method} {template}");
        return body;
    }

    private static string DataId(string body) => JsonDocument.Parse(body).RootElement.GetProperty("data").GetProperty("id").GetString()!;

    [Fact]
    public async Task AllOperations_MatchOpenApiEnvelopes()
    {
        var app = Start(worker: false);
        var anonymous = await app.ClientAsync();
        var supplier = await app.ClientAsync("proveedor1@demo.test");
        var op = await app.ClientAsync("operador@demo.test");

        await Expect(await anonymous.GetAsync("/health"), "GET", "/health", HttpStatusCode.OK);
        await Expect(await anonymous.PostAsJsonAsync("/api/v1/auth/login", new { email = "proveedor1@demo.test", password = TestApp.Password }),
            "POST", "/api/v1/auth/login", HttpStatusCode.OK);
        await Expect(await anonymous.GetAsync("/api/v1/auth/demo-users"), "GET", "/api/v1/auth/demo-users", HttpStatusCode.OK);
        await Expect(await supplier.PostAsJsonAsync("/api/v1/auth/switch-role", new { role = "SUPPLIER" }),
            "POST", "/api/v1/auth/switch-role", HttpStatusCode.OK);
        await Expect(await supplier.GetAsync("/api/v1/invoices"), "GET", "/api/v1/invoices", HttpStatusCode.OK);
        await Expect(await supplier.PostAsJsonAsync("/api/v1/invoices/selection-summary", new { invoiceIds = new[] { "INV-001", "INV-002" } }),
            "POST", "/api/v1/invoices/selection-summary", HttpStatusCode.OK); // ADR-028: sin Idempotency-Key

        var cancelled = DataId(await Expect(await Send(supplier, HttpMethod.Post, "/api/v1/negotiations/simulate", new { invoiceIds = new[] { "INV-002" } }),
            "POST", "/api/v1/negotiations/simulate", HttpStatusCode.Created));
        await Expect(await Send(supplier, HttpMethod.Post, $"/api/v1/negotiations/{cancelled}/confirm"),
            "POST", "/api/v1/negotiations/{negotiationId}/confirm", HttpStatusCode.OK);
        await Expect(await Send(supplier, HttpMethod.Post, $"/api/v1/negotiations/{cancelled}/cancel"),
            "POST", "/api/v1/negotiations/{negotiationId}/cancel", HttpStatusCode.OK);

        var confirmed = await ConfirmedAsync(supplier, "INV-001");
        await Expect(await supplier.GetAsync($"/api/v1/negotiations/{confirmed}"), "GET", "/api/v1/negotiations/{negotiationId}", HttpStatusCode.OK);
        await Expect(await supplier.GetAsync("/api/v1/negotiations"), "GET", "/api/v1/negotiations", HttpStatusCode.OK);
        await Expect(await supplier.GetAsync("/api/v1/credit"), "GET", "/api/v1/credit", HttpStatusCode.OK);
        await Expect(await op.GetAsync("/api/v1/credit"), "GET", "/api/v1/credit", HttpStatusCode.OK);
        await Expect(await Send(op, HttpMethod.Put, "/api/v1/suppliers/S-001/credit-limit", new { limit = "30000.00" }),
            "PUT", "/api/v1/suppliers/{supplierId}/credit-limit", HttpStatusCode.OK);

        await Expect(await Send(op, HttpMethod.Put, "/api/v1/dev/clock", new { mode = "Frozen", instant = "2026-03-02T10:00:00-05:00" }),
            "PUT", "/api/v1/dev/clock", HttpStatusCode.OK);
        await Expect(await Send(op, HttpMethod.Put, "/api/v1/dev/treasury", new { mode = "OK", transientFailures = 0 }),
            "PUT", "/api/v1/dev/treasury", HttpStatusCode.OK);
        await Expect(await op.GetAsync("/api/v1/dev/treasury/payments"), "GET", "/api/v1/dev/treasury/payments", HttpStatusCode.OK);
        await Expect(await Send(op, HttpMethod.Post, $"/api/v1/dev/negotiations/{confirmed}/republish-disbursement"),
            "POST", "/api/v1/dev/negotiations/{negotiationId}/republish-disbursement", HttpStatusCode.Accepted);

        // retry y close necesitan una negociación en DISBURSEMENT_FAILED: segunda API con el trabajador activo.
        var worker = Start();
        var workerSupplier = await worker.ClientAsync("proveedor1@demo.test");
        var workerOp = await worker.ClientAsync("operador@demo.test");
        await SetTreasuryAsync(workerOp, "PERMANENT_REJECTION");
        var failed = await ConfirmedAsync(workerSupplier, "INV-001");
        await WaitForAsync(workerSupplier, failed, "DISBURSEMENT_FAILED");
        await Expect(await Send(workerOp, HttpMethod.Post, $"/api/v1/negotiations/{failed}/retry"),
            "POST", "/api/v1/negotiations/{negotiationId}/retry", HttpStatusCode.OK);
        await WaitForAsync(workerSupplier, failed, "DISBURSEMENT_FAILED");
        await Expect(await Send(workerOp, HttpMethod.Post, $"/api/v1/negotiations/{failed}/close"),
            "POST", "/api/v1/negotiations/{negotiationId}/close", HttpStatusCode.OK);

        await Expect(await Send(op, HttpMethod.Post, "/api/v1/dev/reset"), "POST", "/api/v1/dev/reset", HttpStatusCode.NoContent);

        // Las dos rutas PDF (ADR-025) responden application/pdf, no JSON: su forma se prueba en NegotiationPdfTests.
        _covered.Add("GET /api/v1/negotiations/{negotiationId}/pdf");
        _covered.Add("GET /api/v1/negotiations/pdf");
        Assert.Equal(_spec.Operations().Order(), _covered.Order());
    }

    [Fact]
    public void Spec_BodyWithoutEnvelope_IsRejected()
    {
        Assert.NotEmpty(_spec.Check("GET", "/api/v1/credit", 200, "{\"view\":\"SUPPLIER\",\"payerLimit\":\"1.00\"}"));
        Assert.NotEmpty(_spec.Check("GET", "/health", 200, "{\"data\":{\"status\":\"Healthy\"},\"meta\":{\"correlationId\":\"a\",\"extra\":1}}"));
        Assert.Empty(_spec.Check("GET", "/health", 200, "{\"data\":{\"status\":\"Healthy\"},\"meta\":{\"correlationId\":\"a\"}}"));
    }

    [Fact]
    public async Task Invoices_List_CarriesValueDateInMeta()
    {
        var app = Start(worker: false);
        var supplier = await app.ClientAsync("proveedor1@demo.test");

        var json = await (await supplier.GetAsync("/api/v1/invoices")).ReadRawAsync();

        Assert.Equal("2026-03-02", json.GetProperty("meta").GetProperty("valueDate").GetString());
        Assert.Equal(JsonValueKind.Array, json.GetProperty("data").ValueKind);
    }

    [Fact]
    public async Task Negotiations_Page_UsesPageMetaWithDefaults()
    {
        var app = Start(worker: false);
        var supplier = await app.ClientAsync("proveedor1@demo.test");
        await Send(supplier, HttpMethod.Post, "/api/v1/negotiations/simulate", new { invoiceIds = new[] { "INV-001" } });

        var meta = (await (await supplier.GetAsync("/api/v1/negotiations")).ReadRawAsync()).GetProperty("meta");

        Assert.Equal(1, meta.GetProperty("page").GetInt32());
        Assert.Equal(20, meta.GetProperty("pageSize").GetInt32());
        Assert.Equal(1, meta.GetProperty("totalItems").GetInt32());
        Assert.Equal(1, meta.GetProperty("totalPages").GetInt32());
    }

    [Fact]
    public async Task Error_IsNotWrapped()
    {
        var app = Start(worker: false);
        var supplier = await app.ClientAsync("proveedor1@demo.test");

        var json = await (await supplier.GetAsync("/api/v1/negotiations/00000000-0000-0000-0000-000000000000")).ReadRawAsync();

        Assert.Equal("NOT_FOUND", json.GetProperty("code").GetString());
        Assert.False(json.TryGetProperty("data", out _));
    }
}