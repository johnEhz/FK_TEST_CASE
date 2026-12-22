using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.Time.Testing;

namespace ProntoPago.IntegrationTests;

public sealed class NegotiationTests : IDisposable
{
    private readonly TestApp _app = new();

    public void Dispose() => _app.Dispose();

    private static string Key() => "key-" + Guid.NewGuid().ToString("N");

    private static async Task<JsonElement> Json(HttpResponseMessage r) => await r.ReadJsonAsync();

    private static long Scalar(TestApp app, string sql)
    {
        using var conn = app.OpenRaw();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = sql;
        return Convert.ToInt64(cmd.ExecuteScalar());
    }

    private long Scalar(string sql) => Scalar(_app, sql);

    private static void Exec(TestApp app, string sql)
    {
        using var conn = app.OpenRaw();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = sql;
        cmd.ExecuteNonQuery();
    }

    private static async Task<string> SimulateAsync(HttpClient client, params string[] ids)
    {
        var r = new HttpRequestMessage(HttpMethod.Post, "/api/v1/negotiations/simulate") { Content = JsonContent.Create(new { invoiceIds = ids }) };
        r.Headers.Add("Idempotency-Key", Key());
        var response = await client.SendAsync(r);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await Json(response)).GetProperty("id").GetString()!;
    }

    private static Task<HttpResponseMessage> PostAsync(HttpClient client, string id, string action, string? key = null)
    {
        var r = new HttpRequestMessage(HttpMethod.Post, $"/api/v1/negotiations/{id}/{action}");
        r.Headers.Add("Idempotency-Key", key ?? Key());
        return client.SendAsync(r);
    }

    private static string CodeOf(JsonElement e) => e.GetProperty("code").GetString()!;

    // ------------------------------------------------------------------ confirmar

    [Fact]
    public async Task Confirm_ValidQuote_ReservesCreditInvoicesAndOutboxAtomically()
    {
        var client = await _app.ClientAsync("proveedor1@demo.test");
        var id = await SimulateAsync(client, "INV-001", "INV-002", "INV-004");

        var response = await PostAsync(client, id, "confirm");
        var json = await Json(response);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("CONFIRMED", json.GetProperty("status").GetString());
        Assert.Equal("PAY-" + id.Replace("-", ""), json.GetProperty("paymentReference").GetString());
        Assert.Equal(1, json.GetProperty("disbursementCycle").GetInt32());
        Assert.Equal("2026-03-02T10:00:00-05:00", json.GetProperty("confirmedAt").GetString());
        Assert.Equal("12485.50", json.GetProperty("totals").GetProperty("net").GetString());
        Assert.Equal(3, Scalar("SELECT COUNT(*) FROM invoices WHERE status = 'RESERVED' AND negotiation_id = '" + id + "'"));
        Assert.Equal(3, Scalar("SELECT COUNT(*) FROM negotiation_items WHERE is_active"));
        Assert.Equal(1270050, Scalar("SELECT reserved_cents FROM payers")); // RN-12: suma del valor, no del neto
        Assert.Equal(1270050, Scalar("SELECT reserved_cents FROM suppliers WHERE id = 'S-001'"));
        Assert.Equal(1, Scalar("SELECT COUNT(*) FROM outbox WHERE negotiation_id = '" + id + "' AND status = 'PENDING' AND cycle = 1 AND type = 'DISBURSE'"));
        Assert.Equal(1, Scalar("SELECT COUNT(*) FROM audit_log WHERE kind = 'CREDIT_MOVEMENT' AND credit_movement = 'RESERVE' AND amount_cents = 1270050")); // B-05: sin límite propio solo se audita el pagador

        var credit = await Json(await client.GetAsync("/api/v1/credit"));
        Assert.Equal("37299.50", credit.GetProperty("payerAvailable").GetString());
        Assert.Equal("12700.50", credit.GetProperty("supplier").GetProperty("reserved").GetString());
    }

    [Fact]
    public async Task Confirm_SameKeyTwice_ReplaysAndReservesOnce()
    {
        var client = await _app.ClientAsync("proveedor1@demo.test");
        var id = await SimulateAsync(client, "INV-001");
        var key = Key();

        var first = await PostAsync(client, id, "confirm", key);
        var second = await PostAsync(client, id, "confirm", key);

        Assert.Equal(await first.Content.ReadAsStringAsync(), await second.Content.ReadAsStringAsync());
        Assert.Equal("true", second.Headers.GetValues("Idempotent-Replayed").Single());
        Assert.Equal(1000000, Scalar("SELECT reserved_cents FROM payers"));
        Assert.Equal(1, Scalar("SELECT COUNT(*) FROM outbox"));
    }

    [Fact]
    public async Task Confirm_AlreadyConfirmedWithOtherKey_ReturnsTransitionNotAllowed()
    {
        var client = await _app.ClientAsync("proveedor1@demo.test");
        var id = await SimulateAsync(client, "INV-001");
        await PostAsync(client, id, "confirm");

        var response = await PostAsync(client, id, "confirm");
        var json = await Json(response);

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal("TRANSITION_NOT_ALLOWED", CodeOf(json));
        Assert.Equal("CONFIRM", json.GetProperty("context").GetProperty("action").GetString());
        Assert.Equal("CONFIRMED", json.GetProperty("context").GetProperty("currentStatus").GetString());
        Assert.Equal(1000000, Scalar("SELECT reserved_cents FROM payers"));
    }

    [Fact]
    public async Task Confirm_Es03_TwentyParallelWithSameKey_CreatesOneReservation()
    {
        var client = await _app.ClientAsync("proveedor1@demo.test");
        var id = await SimulateAsync(client, "INV-001");
        var key = Key();

        var responses = await Task.WhenAll(Enumerable.Range(0, 20).Select(_ => PostAsync(client, id, "confirm", key)));

        Assert.All(responses, r => Assert.True(r.StatusCode is HttpStatusCode.OK or HttpStatusCode.Conflict));
        Assert.Contains(responses, r => r.StatusCode == HttpStatusCode.OK);
        Assert.Equal(1000000, Scalar("SELECT reserved_cents FROM payers"));
        Assert.Equal(1, Scalar("SELECT COUNT(*) FROM outbox"));
        Assert.Equal(1, Scalar("SELECT COUNT(*) FROM audit_log WHERE kind = 'STATE_CHANGE' AND to_status = 'CONFIRMED'"));
        Assert.Equal(1, Scalar("SELECT COUNT(*) FROM negotiations"));
    }

    [Fact]
    public async Task Confirm_TwentyParallelWithDifferentKeys_OnlyOneWins()
    {
        var client = await _app.ClientAsync("proveedor1@demo.test");
        var id = await SimulateAsync(client, "INV-001");

        var responses = await Task.WhenAll(Enumerable.Range(0, 20).Select(_ => PostAsync(client, id, "confirm")));

        Assert.Equal(1, responses.Count(r => r.StatusCode == HttpStatusCode.OK));
        foreach (var r in responses.Where(r => r.StatusCode != HttpStatusCode.OK))
        {
            Assert.Equal(HttpStatusCode.Conflict, r.StatusCode);
            Assert.Equal("TRANSITION_NOT_ALLOWED", CodeOf(await Json(r)));
        }

        Assert.Equal(1000000, Scalar("SELECT reserved_cents FROM payers"));
    }

    [Fact]
    public async Task Confirm_Es03_ManyQuotesAtOnce_NeverExceedPayerLimit()
    {
        var one = await _app.ClientAsync("proveedor1@demo.test");
        var two = await _app.ClientAsync("proveedor2@demo.test");
        var quotes = new List<(HttpClient Client, string Id)>();
        foreach (var inv in new[] { "INV-012", "INV-001", "INV-009", "INV-008", "INV-002", "INV-003", "INV-004" })
        {
            quotes.Add((one, await SimulateAsync(one, inv)));
        }

        quotes.Add((two, await SimulateAsync(two, "INV-011")));
        quotes.Add((two, await SimulateAsync(two, "INV-010")));

        var responses = await Task.WhenAll(quotes.Select(q => PostAsync(q.Client, q.Id, "confirm")));

        var ok = responses.Count(r => r.StatusCode == HttpStatusCode.OK);
        foreach (var r in responses.Where(r => r.StatusCode != HttpStatusCode.OK))
        {
            Assert.Equal(HttpStatusCode.Conflict, r.StatusCode);
            Assert.Equal("INSUFFICIENT_CREDIT", CodeOf(await Json(r)));
        }

        var reserved = Scalar("SELECT reserved_cents FROM payers");
        Assert.True(ok >= 1 && ok < quotes.Count);
        Assert.True(reserved <= 5000000, $"reservado {reserved}");
        Assert.Equal(reserved, Scalar("SELECT SUM(amount_cents) FROM invoices WHERE status = 'RESERVED'"));
        Assert.Equal(reserved, Scalar("SELECT SUM(reserved_cents) FROM suppliers"));
        Assert.Equal(ok, Scalar("SELECT COUNT(*) FROM negotiations WHERE status = 'CONFIRMED'"));
        Assert.Equal(ok, Scalar("SELECT COUNT(*) FROM outbox"));
    }

    [Fact]
    public async Task Confirm_Es05_TwoSuppliersCompeteForLastCredit_ExactlyOneWins()
    {
        for (var round = 0; round < 5; round++)
        {
            using var app = new TestApp();
            var one = await app.ClientAsync("proveedor1@demo.test");
            var two = await app.ClientAsync("proveedor2@demo.test");
            var a = await SimulateAsync(one, "INV-012"); // 30.000,00
            var b = await SimulateAsync(two, "INV-011"); // 30.000,00 (cupo 50.000,00)

            var responses = await Task.WhenAll(PostAsync(one, a, "confirm"), PostAsync(two, b, "confirm"));

            Assert.Equal(1, responses.Count(r => r.StatusCode == HttpStatusCode.OK));
            var loser = responses.Single(r => r.StatusCode != HttpStatusCode.OK);
            var json = await Json(loser);
            Assert.Equal(HttpStatusCode.Conflict, loser.StatusCode);
            Assert.Equal("INSUFFICIENT_CREDIT", CodeOf(json));
            Assert.Equal("PAYER", json.GetProperty("context").GetProperty("scope").GetString());
            Assert.Equal(3000000, Scalar(app, "SELECT reserved_cents FROM payers"));
            Assert.Equal(1, Scalar(app, "SELECT COUNT(*) FROM invoices WHERE status = 'RESERVED'"));
            Assert.Equal(1, Scalar(app, "SELECT COUNT(*) FROM outbox"));
        }
    }

    [Fact]
    public async Task Confirm_QuoteExpired_ReturnsQuoteExpiredBeforeAndAfterStatusChangeWithoutEffects()
    {
        var fake = new FakeTimeProvider(DateTimeOffset.Parse("2026-03-02T15:00:00Z"));
        using var app = new TestApp(fake);
        var client = await app.ClientAsync("proveedor1@demo.test");
        var id = await SimulateAsync(client, "INV-001");
        fake.Advance(TimeSpan.FromMinutes(16));

        var first = await PostAsync(client, id, "confirm");
        var second = await PostAsync(client, id, "confirm");

        Assert.Equal(HttpStatusCode.Conflict, first.StatusCode);
        Assert.Equal("QUOTE_EXPIRED", CodeOf(await Json(first)));
        Assert.Equal("QUOTE_EXPIRED", CodeOf(await Json(second)));
        Assert.Equal(0, Scalar(app, "SELECT reserved_cents FROM payers"));
        Assert.Equal(0, Scalar(app, "SELECT COUNT(*) FROM invoices WHERE status = 'RESERVED'"));
        Assert.Equal(0, Scalar(app, "SELECT COUNT(*) FROM outbox"));
        Assert.Equal(1, Scalar(app, "SELECT COUNT(*) FROM negotiations WHERE status = 'EXPIRED'"));
        Assert.Equal(1, Scalar(app, "SELECT COUNT(*) FROM audit_log WHERE to_status = 'EXPIRED' AND actor = 'SYSTEM'"));
    }

    [Fact]
    public async Task Confirm_InvoiceAlreadyTakenByAnotherQuote_IsRejectedAllOrNothing()
    {
        var client = await _app.ClientAsync("proveedor1@demo.test");
        var a = await SimulateAsync(client, "INV-001");
        var b = await SimulateAsync(client, "INV-001", "INV-002"); // dos QUOTED sobre INV-001 pueden coexistir (SUP-02)
        await PostAsync(client, a, "confirm");

        var response = await PostAsync(client, b, "confirm");
        var json = await Json(response);

        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
        Assert.Equal("INVOICES_NOT_ELIGIBLE", CodeOf(json));
        var reason = json.GetProperty("invoices")[0];
        Assert.Equal("INV-001", reason.GetProperty("invoiceId").GetString());
        Assert.Equal("IN_ACTIVE_NEGOTIATION", reason.GetProperty("code").GetString());
        Assert.Equal(1000000, Scalar("SELECT reserved_cents FROM payers")); // solo la primera
        Assert.Equal(1, Scalar("SELECT COUNT(*) FROM invoices WHERE id = 'INV-002' AND status = 'AVAILABLE'")); // todo o nada
        Assert.Equal(1, Scalar("SELECT COUNT(*) FROM negotiations WHERE id = '" + b + "' AND status = 'QUOTED'"));
        Assert.Equal(0, Scalar("SELECT COUNT(*) FROM negotiation_items WHERE negotiation_id = '" + b + "' AND is_active"));
    }

    [Fact]
    public async Task Confirm_SupplierLimitExceeded_RollsEverythingBack()
    {
        Exec(_app, "UPDATE suppliers SET limit_cents = 500000 WHERE id = 'S-001'");
        var client = await _app.ClientAsync("proveedor1@demo.test");
        var id = await SimulateAsync(client, "INV-001");

        var response = await PostAsync(client, id, "confirm");
        var json = await Json(response);

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal("INSUFFICIENT_CREDIT", CodeOf(json));
        Assert.Equal("SUPPLIER", json.GetProperty("context").GetProperty("scope").GetString());
        Assert.Equal(0, Scalar("SELECT reserved_cents FROM payers"));
        Assert.Equal(0, Scalar("SELECT reserved_cents FROM suppliers WHERE id = 'S-001'"));
        Assert.Equal(1, Scalar("SELECT COUNT(*) FROM invoices WHERE id = 'INV-001' AND status = 'AVAILABLE' AND negotiation_id IS NULL"));
        Assert.Equal(0, Scalar("SELECT COUNT(*) FROM outbox"));
        Assert.Equal(1, Scalar("SELECT COUNT(*) FROM negotiations WHERE status = 'QUOTED'"));
    }

    [Fact]
    public async Task Confirm_ForeignUnknownAndMalformedIds_AreIndistinguishable()
    {
        var one = await _app.ClientAsync("proveedor1@demo.test");
        var two = await _app.ClientAsync("proveedor2@demo.test");
        var id = await SimulateAsync(one, "INV-001");

        var foreign = await PostAsync(two, id, "confirm");
        var unknown = await PostAsync(two, Guid.NewGuid().ToString(), "confirm");
        var malformed = await PostAsync(two, "no-es-un-uuid", "confirm");

        foreach (var r in new[] { foreign, unknown, malformed })
        {
            Assert.Equal(HttpStatusCode.NotFound, r.StatusCode);
        }

        var a = await Json(foreign);
        var b = await Json(unknown);
        Assert.Equal(CodeOf(a), CodeOf(b));
        Assert.Equal(a.GetProperty("message").GetString(), b.GetProperty("message").GetString());
        Assert.Equal(0, Scalar("SELECT reserved_cents FROM payers"));
    }

    [Fact]
    public async Task Confirm_Operator_Returns403()
    {
        var one = await _app.ClientAsync("proveedor1@demo.test");
        var op = await _app.ClientAsync("operador@demo.test");
        var id = await SimulateAsync(one, "INV-001");

        Assert.Equal(HttpStatusCode.Forbidden, (await PostAsync(op, id, "confirm")).StatusCode);
    }

    // ------------------------------------------------------------------ cancelar

    [Fact]
    public async Task Cancel_Confirmed_ReleasesCreditInvoicesAndOutbox()
    {
        var client = await _app.ClientAsync("proveedor1@demo.test");
        var id = await SimulateAsync(client, "INV-001", "INV-002");
        await PostAsync(client, id, "confirm");

        var response = await PostAsync(client, id, "cancel");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("CANCELLED", (await Json(response)).GetProperty("status").GetString());
        Assert.Equal(0, Scalar("SELECT reserved_cents FROM payers"));
        Assert.Equal(0, Scalar("SELECT reserved_cents FROM suppliers WHERE id = 'S-001'"));
        Assert.Equal(0, Scalar("SELECT COUNT(*) FROM invoices WHERE status = 'RESERVED'"));
        Assert.Equal(0, Scalar("SELECT COUNT(*) FROM negotiation_items WHERE is_active"));
        Assert.Equal(1, Scalar("SELECT COUNT(*) FROM outbox WHERE status = 'DONE'"));
        Assert.Equal(1, Scalar("SELECT COUNT(*) FROM audit_log WHERE credit_movement = 'RELEASE'")); // B-05

        // Las facturas vuelven a poder negociarse.
        var again = await SimulateAsync(client, "INV-001");
        Assert.Equal(HttpStatusCode.OK, (await PostAsync(client, again, "confirm")).StatusCode);
    }

    [Fact]
    public async Task Cancel_NotConfirmed_ReturnsTransitionNotAllowedWithoutChanges()
    {
        var client = await _app.ClientAsync("proveedor1@demo.test");
        var quoted = await SimulateAsync(client, "INV-001");
        var confirmed = await SimulateAsync(client, "INV-002");
        await PostAsync(client, confirmed, "confirm");
        await PostAsync(client, confirmed, "cancel");

        var fromQuoted = await Json(await PostAsync(client, quoted, "cancel"));
        var fromCancelled = await PostAsync(client, confirmed, "cancel");

        Assert.Equal("TRANSITION_NOT_ALLOWED", CodeOf(fromQuoted));
        Assert.Equal("QUOTED", fromQuoted.GetProperty("context").GetProperty("currentStatus").GetString());
        Assert.Equal("CANCEL", fromQuoted.GetProperty("context").GetProperty("action").GetString());
        Assert.Equal(HttpStatusCode.Conflict, fromCancelled.StatusCode);
        Assert.Equal("CANCELLED", (await Json(fromCancelled)).GetProperty("context").GetProperty("currentStatus").GetString());
        Assert.Equal(0, Scalar("SELECT reserved_cents FROM payers"));
    }

    [Fact]
    public async Task Cancel_ParallelWithDifferentKeys_OnlyOneWinsAndCreditIsReleasedOnce()
    {
        var client = await _app.ClientAsync("proveedor1@demo.test");
        var id = await SimulateAsync(client, "INV-001");
        await PostAsync(client, id, "confirm");

        var responses = await Task.WhenAll(Enumerable.Range(0, 10).Select(_ => PostAsync(client, id, "cancel")));

        Assert.Equal(1, responses.Count(r => r.StatusCode == HttpStatusCode.OK));
        Assert.Equal(0, Scalar("SELECT reserved_cents FROM payers"));
        Assert.Equal(1, Scalar("SELECT COUNT(*) FROM audit_log WHERE credit_movement = 'RELEASE'")); // B-05
    }

    [Fact]
    public async Task Cancel_InconsistentCredit_AbortsAndRollsBack()
    {
        var client = await _app.ClientAsync("proveedor1@demo.test");
        var id = await SimulateAsync(client, "INV-001");
        await PostAsync(client, id, "confirm");
        Exec(_app, "UPDATE payers SET reserved_cents = 0"); // fuerza un UPDATE de liberación con 0 filas

        var response = await PostAsync(client, id, "cancel");

        Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
        Assert.Equal("INTERNAL_ERROR", CodeOf(await Json(response)));
        Assert.Equal(1, Scalar("SELECT COUNT(*) FROM negotiations WHERE id = '" + id + "' AND status = 'CONFIRMED'"));
        Assert.Equal(1, Scalar("SELECT COUNT(*) FROM invoices WHERE id = 'INV-001' AND status = 'RESERVED'"));
        Assert.Equal(1, Scalar("SELECT COUNT(*) FROM negotiation_items WHERE is_active"));
        Assert.Equal(0, Scalar("SELECT COUNT(*) FROM audit_log WHERE to_status = 'CANCELLED'"));
    }

    // ------------------------------------------------------------------ consultas

    [Fact]
    public async Task Get_Own_ReturnsTimelineInOrderWithoutGaps()
    {
        var client = await _app.ClientAsync("proveedor1@demo.test");
        var id = await SimulateAsync(client, "INV-001");
        await PostAsync(client, id, "confirm");

        var json = await Json(await client.GetAsync($"/api/v1/negotiations/{id}"));
        var timeline = json.GetProperty("timeline").EnumerateArray().ToList();

        Assert.Equal("CONFIRMED", json.GetProperty("status").GetString());
        Assert.Equal([1, 2, 3], timeline.Select(e => e.GetProperty("sequence").GetInt32()).ToArray());
        Assert.Equal(["STATE_CHANGE", "STATE_CHANGE", "CREDIT_MOVEMENT"], timeline.Select(e => e.GetProperty("type").GetString()!).ToArray());
        Assert.Equal("QUOTED", timeline[0].GetProperty("toStatus").GetString());
        Assert.Equal("SUPPLIER:S-001", timeline[1].GetProperty("actor").GetString());
        Assert.Equal("10000.00", timeline[2].GetProperty("amount").GetString());
        Assert.False(string.IsNullOrEmpty(timeline[1].GetProperty("correlationId").GetString()));
    }

    [Fact]
    public async Task Get_OtherSupplierOrUnknown_ReturnsIdenticalNotFound_AndOperatorSeesAny()
    {
        var one = await _app.ClientAsync("proveedor1@demo.test");
        var two = await _app.ClientAsync("proveedor2@demo.test");
        var op = await _app.ClientAsync("operador@demo.test");
        var id = await SimulateAsync(one, "INV-001");

        var foreign = await two.GetAsync($"/api/v1/negotiations/{id}");
        var unknown = await two.GetAsync($"/api/v1/negotiations/{Guid.NewGuid()}");
        var asOperator = await op.GetAsync($"/api/v1/negotiations/{id}");

        Assert.Equal(HttpStatusCode.NotFound, foreign.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, unknown.StatusCode);
        var a = await Json(foreign);
        var b = await Json(unknown);
        Assert.Equal(CodeOf(a), CodeOf(b));
        Assert.Equal(a.GetProperty("message").GetString(), b.GetProperty("message").GetString());
        Assert.False(a.TryGetProperty("context", out _));
        Assert.Equal(HttpStatusCode.OK, asOperator.StatusCode);
    }

    [Fact]
    public async Task Get_ExpiredQuote_IsReturnedAsExpired()
    {
        var fake = new FakeTimeProvider(DateTimeOffset.Parse("2026-03-02T15:00:00Z"));
        using var app = new TestApp(fake);
        var client = await app.ClientAsync("proveedor1@demo.test");
        var id = await SimulateAsync(client, "INV-001");
        fake.Advance(TimeSpan.FromMinutes(20));

        var json = await Json(await client.GetAsync($"/api/v1/negotiations/{id}"));

        Assert.Equal("EXPIRED", json.GetProperty("status").GetString());
        Assert.Equal(1, Scalar(app, "SELECT COUNT(*) FROM audit_log WHERE to_status = 'EXPIRED'"));
    }

    [Fact]
    public async Task List_SupplierSeesOnlyOwn_OperatorSeesAll_WithFilterAndPaging()
    {
        var one = await _app.ClientAsync("proveedor1@demo.test");
        var two = await _app.ClientAsync("proveedor2@demo.test");
        var op = await _app.ClientAsync("operador@demo.test");
        await SimulateAsync(one, "INV-001");
        await SimulateAsync(one, "INV-002");
        var third = await SimulateAsync(one, "INV-003");
        await SimulateAsync(two, "INV-010");
        await PostAsync(one, third, "confirm");

        var own = await (await one.GetAsync("/api/v1/negotiations")).ReadRawAsync();
        var all = await (await op.GetAsync("/api/v1/negotiations")).ReadRawAsync();
        var confirmedOnly = await (await one.GetAsync("/api/v1/negotiations?status=CONFIRMED")).ReadRawAsync();
        var pageOne = await (await op.GetAsync("/api/v1/negotiations?page=1&pageSize=3")).ReadRawAsync();
        var pageTwo = await (await op.GetAsync("/api/v1/negotiations?page=2&pageSize=3")).ReadRawAsync();

        Assert.Equal(3, own.GetProperty("meta").GetProperty("totalItems").GetInt32());
        Assert.All(own.GetProperty("data").EnumerateArray(), i => Assert.Equal("S-001", i.GetProperty("supplierId").GetString()));
        Assert.Equal(4, all.GetProperty("meta").GetProperty("totalItems").GetInt32());
        Assert.Equal(1, confirmedOnly.GetProperty("meta").GetProperty("totalItems").GetInt32());
        Assert.Equal(third, confirmedOnly.GetProperty("data")[0].GetProperty("id").GetString());
        Assert.Equal(1, confirmedOnly.GetProperty("data")[0].GetProperty("invoiceCount").GetInt32());
        Assert.Equal(3, pageOne.GetProperty("data").GetArrayLength());
        Assert.Equal(1, pageTwo.GetProperty("data").GetArrayLength());
        Assert.Equal(2, pageOne.GetProperty("meta").GetProperty("totalPages").GetInt32());
    }

    [Theory]
    [InlineData("page=0")]
    [InlineData("pageSize=0")]
    [InlineData("pageSize=101")]
    [InlineData("status=NOPE")]
    [InlineData("page=abc")]
    public async Task List_InvalidQuery_ReturnsValidationError(string query)
    {
        var client = await _app.ClientAsync("proveedor1@demo.test");

        var response = await client.GetAsync("/api/v1/negotiations?" + query);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("VALIDATION_ERROR", CodeOf(await Json(response)));
    }

    [Theory]
    [InlineData("page=abc", "page")]
    [InlineData("pageSize=abc", "pageSize")]
    public async Task List_NonNumericPaging_KeepsMessageWithoutPropertyName(string query, string field)
    {
        var client = await _app.ClientAsync("proveedor1@demo.test");

        var response = await client.GetAsync("/api/v1/negotiations?" + query);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var detail = (await Json(response)).GetProperty("fields")[0];
        Assert.Equal(field, detail.GetProperty("field").GetString());
        Assert.Equal("INVALID_VALUE", detail.GetProperty("code").GetString());
        Assert.Equal("The value 'abc' is not valid.", detail.GetProperty("message").GetString());
    }
}
