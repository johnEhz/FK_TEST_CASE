using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.DependencyInjection;
using ProntoPago.Application.Ports;

namespace ProntoPago.IntegrationTests;

public sealed class BusinessTests : IDisposable
{
    private readonly TestApp _app = new();

    public void Dispose() => _app.Dispose();

    private static string Key() => "key-" + Guid.NewGuid().ToString("N");

    private static HttpRequestMessage Simulate(string[] ids, string? key = null)
    {
        var r = new HttpRequestMessage(HttpMethod.Post, "/api/v1/negotiations/simulate")
        {
            Content = JsonContent.Create(new { invoiceIds = ids }),
        };
        r.Headers.Add("Idempotency-Key", key ?? Key());
        return r;
    }

    private static async Task<JsonElement> Json(HttpResponseMessage r) => await r.Content.ReadFromJsonAsync<JsonElement>();

    private long Scalar(string sql)
    {
        using var conn = _app.OpenRaw();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = sql;
        return Convert.ToInt64(cmd.ExecuteScalar());
    }

    [Fact]
    public async Task Invoices_Supplier_ListsOwnWithEligibilityAndReasons()
    {
        var client = await _app.ClientAsync("proveedor1@demo.test");

        var response = await client.GetAsync("/api/v1/invoices");
        var json = await Json(response);
        var items = json.GetProperty("items").EnumerateArray().ToDictionary(i => i.GetProperty("id").GetString()!);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("2026-03-02", json.GetProperty("valueDate").GetString());
        Assert.Equal(11, items.Count);
        Assert.DoesNotContain("INV-010", items.Keys); // de S-002
        Assert.True(items["INV-001"].GetProperty("eligible").GetBoolean());
        Assert.Equal(45, items["INV-001"].GetProperty("termDays").GetInt32());
        Assert.Equal("10000.00", items["INV-001"].GetProperty("amount").GetString());
        Assert.Equal("TERM_TOO_SHORT", items["INV-005"].GetProperty("ineligibleReasons")[0].GetProperty("code").GetString());
        Assert.Equal("TERM_TOO_LONG", items["INV-006"].GetProperty("ineligibleReasons")[0].GetProperty("code").GetString());
        Assert.Equal("INVOICE_NOT_AVAILABLE", items["INV-007"].GetProperty("ineligibleReasons")[0].GetProperty("code").GetString());
        Assert.Equal("INVOICE_NOT_AVAILABLE", items["INV-013"].GetProperty("ineligibleReasons")[0].GetProperty("code").GetString());
    }

    [Fact]
    public async Task Invoices_Operator_Returns403()
    {
        var client = await _app.ClientAsync("operador@demo.test");

        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync("/api/v1/invoices")).StatusCode);
    }

    [Fact]
    public async Task Invoices_OnNonBusinessDay_UsesNextBusinessDayAsValueDate()
    {
        using var app = new TestApp(extra: new() { ["Clock:Instant"] = "2026-03-07T10:00:00-05:00" }); // sÃ¡bado; lunes 9 festivo
        var client = await app.ClientAsync("proveedor1@demo.test");

        var json = await Json(await client.GetAsync("/api/v1/invoices"));

        Assert.Equal("2026-03-10", json.GetProperty("valueDate").GetString());
    }

    [Fact]
    public async Task Simulate_Es01Batch_ReturnsAnnexBValuesAndReservesNothing()
    {
        var client = await _app.ClientAsync("proveedor1@demo.test");
        var creditBefore = await Json(await client.GetAsync("/api/v1/credit"));

        var response = await client.SendAsync(Simulate(["INV-001", "INV-002", "INV-004"]));
        var json = await Json(response);
        var items = json.GetProperty("items");

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.Equal("QUOTED", json.GetProperty("status").GetString());
        Assert.Equal("S-001", json.GetProperty("supplierId").GetString());
        Assert.Equal("2026-03-02", json.GetProperty("valueDate").GetString());
        Assert.Equal("2026-03-02T10:00:00-05:00", json.GetProperty("createdAt").GetString());
        Assert.Equal("2026-03-02T10:15:00-05:00", json.GetProperty("expiresAt").GetString());
        Assert.Equal(JsonValueKind.Null, json.GetProperty("confirmedAt").ValueKind);
        Assert.Equal(JsonValueKind.Null, json.GetProperty("paymentReference").ValueKind);
        Assert.Equal(0, json.GetProperty("disbursementCycle").GetInt32());
        Assert.Equal("131.25", items[0].GetProperty("discount").GetString());
        Assert.Equal("50.00", items[0].GetProperty("commission").GetString());
        Assert.Equal("9818.75", items[0].GetProperty("net").GetString());
        Assert.Equal("0.1050", items[0].GetProperty("annualRate").GetString());
        Assert.Equal("2469.25", items[1].GetProperty("net").GetString());
        Assert.Equal("197.50", items[2].GetProperty("net").GetString());
        var totals = json.GetProperty("totals");
        Assert.Equal("12700.50", totals.GetProperty("amount").GetString());
        Assert.Equal("150.50", totals.GetProperty("discount").GetString());
        Assert.Equal("64.50", totals.GetProperty("commission").GetString());
        Assert.Equal("12485.50", totals.GetProperty("net").GetString());

        // RN-10: sin reserva. Facturas disponibles, cupo igual, Ã­tems inactivos, una fila de auditorÃ­a.
        Assert.Equal(0, Scalar("SELECT COUNT(*) FROM invoices WHERE status = 'RESERVED'"));
        Assert.Equal(0, Scalar("SELECT SUM(reserved_cents) FROM payers"));
        Assert.Equal(3, Scalar("SELECT COUNT(*) FROM negotiation_items WHERE is_active = 0"));
        Assert.Equal(0, Scalar("SELECT COUNT(*) FROM negotiation_items WHERE is_active = 1"));
        Assert.Equal(1, Scalar("SELECT COUNT(*) FROM audit_log WHERE kind = 'STATE_CHANGE' AND to_status = 'QUOTED' AND actor = 'SUPPLIER:S-001'"));
        var creditAfter = await Json(await client.GetAsync("/api/v1/credit"));
        Assert.Equal(creditBefore.ToString(), creditAfter.ToString());
    }

    [Fact]
    public async Task Simulate_Es02Batch_ReturnsReasonForEachInvoiceAndCreatesNothing()
    {
        var client = await _app.ClientAsync("proveedor1@demo.test");

        var response = await client.SendAsync(Simulate(["INV-005", "INV-010", "INV-013"]));
        var json = await Json(response);
        var reasons = json.GetProperty("invoices").EnumerateArray()
            .Select(i => $"{i.GetProperty("invoiceId").GetString()}:{i.GetProperty("code").GetString()}").ToArray();

        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
        Assert.Equal("INVOICES_NOT_ELIGIBLE", json.GetProperty("code").GetString());
        Assert.Equal(["INV-005:TERM_TOO_SHORT", "INV-010:NOT_FOUND", "INV-013:INVOICE_NOT_AVAILABLE"], reasons);
        Assert.Equal(0, Scalar("SELECT COUNT(*) FROM negotiations"));
    }

    [Fact]
    public async Task Simulate_ForeignAndMissingInvoice_AreIndistinguishable()
    {
        var client = await _app.ClientAsync("proveedor1@demo.test");

        var foreign = await Json(await client.SendAsync(Simulate(["INV-010"])));
        var missing = await Json(await client.SendAsync(Simulate(["INV-999"])));

        Assert.Equal(foreign.GetProperty("invoices")[0].GetProperty("code").GetString(),
            missing.GetProperty("invoices")[0].GetProperty("code").GetString());
        Assert.Equal(foreign.GetProperty("invoices")[0].GetProperty("message").GetString(),
            missing.GetProperty("invoices")[0].GetProperty("message").GetString());
    }

    [Fact]
    public async Task Simulate_DuplicateId_ReportsDuplicateInBatch()
    {
        var client = await _app.ClientAsync("proveedor1@demo.test");

        var response = await client.SendAsync(Simulate(["INV-001", "INV-001"]));
        var codes = (await Json(response)).GetProperty("invoices").EnumerateArray().Select(i => i.GetProperty("code").GetString()!).ToArray();

        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
        Assert.Equal(["DUPLICATE_IN_BATCH"], codes);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(51)]
    public async Task Simulate_BatchSizeOutOfRange_ReturnsValidationError(int count)
    {
        var client = await _app.ClientAsync("proveedor1@demo.test");

        var response = await client.SendAsync(Simulate(Enumerable.Range(1, count).Select(i => $"INV-{i:000}").ToArray()));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("invoiceIds", (await Json(response)).GetProperty("fields")[0].GetProperty("field").GetString());
    }

    [Theory]
    [InlineData("amount")]
    [InlineData("rate")]
    [InlineData("status")]
    [InlineData("role")]
    [InlineData("supplierId")]
    public async Task Simulate_ClientSendsForbiddenField_ReturnsValidationError(string field)
    {
        var client = await _app.ClientAsync("proveedor1@demo.test");
        var request = new HttpRequestMessage(HttpMethod.Post, "/api/v1/negotiations/simulate")
        {
            Content = new StringContent($"{{\"invoiceIds\":[\"INV-001\"],\"{field}\":\"x\"}}", Encoding.UTF8, "application/json"),
        };
        request.Headers.Add("Idempotency-Key", Key());

        var response = await client.SendAsync(request);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("VALIDATION_ERROR", (await Json(response)).GetProperty("code").GetString());
        Assert.Equal(0, Scalar("SELECT COUNT(*) FROM negotiations"));
    }

    [Fact]
    public async Task Simulate_Operator_Returns403()
    {
        var client = await _app.ClientAsync("operador@demo.test");

        Assert.Equal(HttpStatusCode.Forbidden, (await client.SendAsync(Simulate(["INV-001"]))).StatusCode);
    }

    [Fact]
    public async Task Simulate_SameKeyTwice_CreatesOneQuoteAndReplaysTheSameBody()
    {
        var client = await _app.ClientAsync("proveedor1@demo.test");
        var key = Key();

        var first = await client.SendAsync(Simulate(["INV-001"], key));
        var second = await client.SendAsync(Simulate(["INV-001"], key));

        Assert.Equal(HttpStatusCode.Created, second.StatusCode);
        Assert.Equal(await first.Content.ReadAsStringAsync(), await second.Content.ReadAsStringAsync());
        Assert.Equal("true", second.Headers.GetValues("Idempotent-Replayed").Single());
        Assert.Equal(1, Scalar("SELECT COUNT(*) FROM negotiations"));
    }

    [Fact]
    public async Task Simulate_SameKeyOtherRoute_ReturnsKeyReused()
    {
        var client = await _app.ClientAsync("proveedor1@demo.test");
        var key = Key();
        await client.SendAsync(Simulate(["INV-001"], key));
        var other = new HttpRequestMessage(HttpMethod.Post, "/api/v1/test/echo2");
        other.Headers.Add("Idempotency-Key", key);

        var response = await client.SendAsync(other);

        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
        Assert.Equal("IDEMPOTENCY_KEY_REUSED", (await Json(response)).GetProperty("code").GetString());
    }

    [Fact]
    public async Task Simulate_ParallelSameKey_CreatesExactlyOneQuote()
    {
        var client = await _app.ClientAsync("proveedor1@demo.test");
        var key = Key();

        var responses = await Task.WhenAll(Enumerable.Range(0, 10).Select(_ => client.SendAsync(Simulate(["INV-001", "INV-002"], key))));

        Assert.All(responses, r => Assert.True(r.StatusCode is HttpStatusCode.Created or HttpStatusCode.Conflict));
        Assert.Equal(1, Scalar("SELECT COUNT(*) FROM negotiations"));
    }

    [Fact]
    public async Task Simulate_ResponseSavedInSameTransaction_SurvivesMiddlewareCompletionFailure()
    {
        // A-01: el middleware no puede guardar la respuesta (simula una caÃ­da tras el commit);
        // la fila ya estÃ¡ COMPLETED porque se guardÃ³ dentro de la transacciÃ³n de los efectos.
        using var app = new TestApp(configure: s =>
            s.AddScoped<IIdempotencyStore>(sp => new CompletionDroppedStore(sp.GetRequiredService<ProntoPago.Infrastructure.Persistence.EfIdempotencyStore>())));
        var client = await app.ClientAsync("proveedor1@demo.test");
        var key = Key();

        var first = await client.SendAsync(Simulate(["INV-001"], key));
        using var conn = app.OpenRaw();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT status || ':' || response_status FROM idempotency_keys WHERE \"key\" = '" + key + "'";
        var stored = (string?)cmd.ExecuteScalar();
        var second = await client.SendAsync(Simulate(["INV-001"], key));

        Assert.Equal(HttpStatusCode.Created, first.StatusCode);
        Assert.Equal("COMPLETED:201", stored);
        Assert.Equal(await first.Content.ReadAsStringAsync(), await second.Content.ReadAsStringAsync());
        Assert.Equal("true", second.Headers.GetValues("Idempotent-Replayed").Single());
    }

    [Fact]
    public async Task Simulate_QuoteAt2359_ExpiresAtMidnight()
    {
        using var app = new TestApp(extra: new() { ["Clock:Instant"] = "2026-03-02T23:59:00-05:00" });
        var client = await app.ClientAsync("proveedor1@demo.test");

        var json = await Json(await client.SendAsync(Simulate(["INV-001"])));

        Assert.Equal("2026-03-03T00:00:00-05:00", json.GetProperty("expiresAt").GetString());
    }

    [Fact]
    public async Task Request_InProgressBeyondWait_ReturnsRequestInProgressWithRetryAfter()
    {
        using var app = new TestApp(extra: new() { ["Idempotency:WaitSeconds"] = "1" });
        var client = await app.ClientAsync("proveedor1@demo.test");
        var key = Key();
        HttpRequestMessage Slow()
        {
            var r = new HttpRequestMessage(HttpMethod.Post, "/api/v1/test/echo")
            {
                Content = new StringContent("{\"name\":\"slow-" + key + "\"}", Encoding.UTF8, "application/json"),
            };
            r.Headers.Add("Idempotency-Key", key);
            r.Headers.Add("X-Delay-Ms", "2500");
            return r;
        }

        var first = client.SendAsync(Slow());
        await Task.Delay(300);
        var second = await client.SendAsync(Slow());
        await first;

        Assert.Equal(HttpStatusCode.Conflict, second.StatusCode);
        Assert.Equal("REQUEST_IN_PROGRESS", (await Json(second)).GetProperty("code").GetString());
        Assert.Equal("1", second.Headers.GetValues("Retry-After").Single());
    }

    [Fact]
    public async Task Credit_Supplier_ReturnsPayerAndOwnView()
    {
        var client = await _app.ClientAsync("proveedor1@demo.test");

        var json = await Json(await client.GetAsync("/api/v1/credit"));

        Assert.Equal("SUPPLIER", json.GetProperty("view").GetString());
        Assert.Equal("50000.00", json.GetProperty("payerLimit").GetString());
        Assert.Equal("50000.00", json.GetProperty("payerAvailable").GetString());
        var supplier = json.GetProperty("supplier");
        Assert.Equal("S-001", supplier.GetProperty("supplierId").GetString());
        Assert.Equal("0.00", supplier.GetProperty("reserved").GetString());
        Assert.Equal(JsonValueKind.Null, supplier.GetProperty("limit").ValueKind);
        Assert.Equal(JsonValueKind.Null, supplier.GetProperty("available").ValueKind);
    }

    [Fact]
    public async Task Credit_Operator_ReturnsPayerAndAllSuppliers()
    {
        var client = await _app.ClientAsync("operador@demo.test");

        var json = await Json(await client.GetAsync("/api/v1/credit"));

        Assert.Equal("OPERATOR", json.GetProperty("view").GetString());
        Assert.Equal("P-001", json.GetProperty("payer").GetProperty("id").GetString());
        Assert.Equal("50000.00", json.GetProperty("payer").GetProperty("available").GetString());
        Assert.Equal(["S-001", "S-002"], json.GetProperty("suppliers").EnumerateArray().Select(s => s.GetProperty("supplierId").GetString()!).ToArray());
    }

    [Fact]
    public async Task Credit_WithoutToken_Returns401()
    {
        var client = await _app.ClientAsync();

        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/v1/credit")).StatusCode);
    }

    [Fact]
    public async Task Cors_ErrorResponse_KeepsAllowOriginHeader()
    {
        var client = await _app.ClientAsync();
        var request = new HttpRequestMessage(HttpMethod.Get, "/api/v1/credit");
        request.Headers.Add("Origin", "http://localhost:4200");

        var response = await client.SendAsync(request);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Equal("http://localhost:4200", response.Headers.GetValues("Access-Control-Allow-Origin").Single());
    }

    [Fact]
    public async Task Cors_BusinessErrorResponse_KeepsAllowOriginHeader()
    {
        var client = await _app.ClientAsync("proveedor1@demo.test");
        var request = Simulate(["INV-005"]);
        request.Headers.Add("Origin", "http://localhost:4200");

        var response = await client.SendAsync(request);

        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
        Assert.Equal("http://localhost:4200", response.Headers.GetValues("Access-Control-Allow-Origin").Single());
    }

    /// <summary>Descarta la finalizaciÃ³n del middleware para probar que la respuesta ya se guardÃ³ con los efectos.</summary>
    private sealed class CompletionDroppedStore(ProntoPago.Infrastructure.Persistence.EfIdempotencyStore inner) : IIdempotencyStore
    {
        public Task<bool> TryBeginAsync(string callerId, string key, string requestHash, string correlationId,
            DateTimeOffset now, DateTimeOffset lockedUntil, DateTimeOffset expiresAt, CancellationToken ct) =>
            inner.TryBeginAsync(callerId, key, requestHash, correlationId, now, lockedUntil, expiresAt, ct);

        public Task<IdempotencyRecord?> GetAsync(string callerId, string key, CancellationToken ct) => inner.GetAsync(callerId, key, ct);

        public Task<bool> TryTakeOverAsync(string callerId, string key, string requestHash,
            DateTimeOffset now, DateTimeOffset lockedUntil, CancellationToken ct) =>
            inner.TryTakeOverAsync(callerId, key, requestHash, now, lockedUntil, ct);

        public Task CompleteAsync(string callerId, string key, int responseStatus, string responseBody, CancellationToken ct) =>
            Task.CompletedTask;

        public Task ReleaseAsync(string callerId, string key, CancellationToken ct) => inner.ReleaseAsync(callerId, key, ct);

        public Task<int> PurgeExpiredAsync(DateTimeOffset now, CancellationToken ct) => inner.PurgeExpiredAsync(now, ct);
    }
}

