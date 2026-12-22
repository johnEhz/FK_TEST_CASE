using System.Net;

namespace ProntoPago.AcceptanceTests;

/// <summary>
/// Escenarios que necesitan confirmar y la máquina de estados (BE-3): ES-03, ES-05, ES-10 (a), ES-11 (recurso ajeno),
/// RF-X1 y la revalidación de dos cotizaciones de una misma factura. No dependen del desembolso: el estado final
/// puede ser CONFIRMED, DISBURSING o DISBURSED según el worker (BE-4), y el cupo se comprueba como reservado + utilizado.
/// </summary>
public sealed class Be3ScenarioTests : IDisposable
{
    private static readonly string[] AfterConfirm = ["CONFIRMED", "DISBURSING", "DISBURSED"];
    private readonly AcceptanceApp _app = new();

    public void Dispose() => _app.Dispose();

    private long PayerHeld() => _app.Scalar("SELECT reserved_cents + used_cents FROM payers");

    [Fact(Skip = Pending.Be3)]
    public async Task Confirm_ValidQuote_ReservesInvoicesAndCreditInOneStep()
    {
        var s1 = await _app.LoginAsync(AcceptanceApp.Supplier1);
        var id = await AcceptanceApp.Simulate(s1, "INV-001", "INV-002", "INV-004");

        var r = await AcceptanceApp.Confirm(s1, id);

        Assert.Equal(HttpStatusCode.OK, r.Status);
        Assert.Contains(r.Str("status"), AfterConfirm);
        Assert.Equal(1_270_050, PayerHeld()); // RN-12: suma del valor de las facturas, no del neto
        Assert.Equal(0, _app.Scalar("SELECT COUNT(*) FROM invoices WHERE id IN ('INV-001','INV-002','INV-004') AND status = 'AVAILABLE'"));
        Assert.Equal(3, _app.Scalar("SELECT COUNT(*) FROM negotiation_items WHERE is_active = 1"));
        Assert.Equal(1, _app.Scalar($"SELECT COUNT(*) FROM audit_log WHERE negotiation_id = '{id}' AND to_status = 'CONFIRMED'"));
        Assert.False(string.IsNullOrWhiteSpace(r.Str("paymentReference")));
    }

    [Fact(Skip = Pending.Be3)]
    public async Task Es03_SameConfirmationSameKeyTwice_CreatesOneNegotiationAndOneReservation()
    {
        var s1 = await _app.LoginAsync(AcceptanceApp.Supplier1);
        var id = await AcceptanceApp.Simulate(s1, "INV-001");
        var key = Api.NewKey("es03");

        var first = await AcceptanceApp.Confirm(s1, id, key);
        var second = await AcceptanceApp.Confirm(s1, id, key);

        Assert.Equal(HttpStatusCode.OK, first.Status);
        Assert.Equal(first.Status, second.Status);
        Assert.Equal(first.Raw, second.Raw);
        Assert.Equal("true", second.Headers.GetValues("Idempotent-Replayed").Single());
        Assert.Equal(1_000_000, PayerHeld());
        Assert.Equal(1, _app.Scalar($"SELECT COUNT(*) FROM audit_log WHERE negotiation_id = '{id}' AND to_status = 'CONFIRMED'"));
    }

    [Fact(Skip = Pending.Be3)]
    public async Task Es03_TwentyParallelConfirmationsSameKey_ProduceOneNegotiationAndOneReservation()
    {
        var s1 = await _app.LoginAsync(AcceptanceApp.Supplier1);
        var id = await AcceptanceApp.Simulate(s1, "INV-001");
        var key = Api.NewKey("es03p");
        using var gate = new ManualResetEventSlim(false);

        var tasks = Enumerable.Range(0, 20).Select(_ => Task.Run(async () =>
        {
            gate.Wait();
            return await AcceptanceApp.Confirm(s1, id, key);
        })).ToArray();
        gate.Set();
        var results = await Task.WhenAll(tasks);

        var ok = results.Where(r => r.Status == HttpStatusCode.OK).ToList();
        Assert.NotEmpty(ok);
        Assert.All(ok, r => Assert.Equal(ok[0].Raw, r.Raw)); // misma respuesta para todos (RN-18)
        // La espera acotada puede devolver REQUEST_IN_PROGRESS; nunca otro resultado.
        Assert.All(results.Except(ok), r =>
        {
            Assert.Equal(HttpStatusCode.Conflict, r.Status);
            Assert.Equal("REQUEST_IN_PROGRESS", r.Code);
        });
        Assert.Equal(1, _app.Scalar("SELECT COUNT(*) FROM negotiations WHERE status <> 'QUOTED'"));
        Assert.Equal(1, _app.Scalar("SELECT COUNT(*) FROM negotiation_items WHERE is_active = 1"));
        Assert.Equal(1, _app.Scalar($"SELECT COUNT(*) FROM audit_log WHERE negotiation_id = '{id}' AND to_status = 'CONFIRMED'"));
        Assert.Equal(1_000_000, PayerHeld());
    }

    [Fact(Skip = Pending.Be3)]
    public async Task Es03_TwentyParallelConfirmationsDistinctKeys_ReserveOnlyOnce()
    {
        // Sin la misma clave, la protección es la restricción de una sola negociación activa por factura (RN-08).
        var s1 = await _app.LoginAsync(AcceptanceApp.Supplier1);
        var id = await AcceptanceApp.Simulate(s1, "INV-001");
        using var gate = new ManualResetEventSlim(false);

        var tasks = Enumerable.Range(0, 20).Select(i => Task.Run(async () =>
        {
            gate.Wait();
            return await AcceptanceApp.Confirm(s1, id, Api.NewKey($"d{i}"));
        })).ToArray();
        gate.Set();
        var results = await Task.WhenAll(tasks);

        Assert.Contains(results, r => r.Status == HttpStatusCode.OK);
        Assert.All(results.Where(r => r.Status != HttpStatusCode.OK), r =>
        {
            Assert.Equal(HttpStatusCode.Conflict, r.Status);
            Assert.Equal("TRANSITION_NOT_ALLOWED", r.Code);
        });
        Assert.Equal(1, _app.Scalar("SELECT COUNT(*) FROM negotiation_items WHERE is_active = 1"));
        Assert.Equal(1_000_000, PayerHeld());
    }

    [Theory(Skip = Pending.Be3)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(5)]
    public async Task Es05_TwoSuppliersConfirmAtOnceOverTheLimit_OnlyOneWinsAndAvailableNeverNegative(int round)
    {
        // Cada ronda usa una base nueva. INV-012 (S-001) e INV-011 (S-002): 30.000,00 cada una; juntas 60.000,00 > 50.000,00.
        using var app = new AcceptanceApp();
        var s1 = await app.LoginAsync(AcceptanceApp.Supplier1);
        var s2 = await app.LoginAsync(AcceptanceApp.Supplier2);
        var q1 = await AcceptanceApp.Simulate(s1, "INV-012");
        var q2 = await AcceptanceApp.Simulate(s2, "INV-011");
        using var gate = new ManualResetEventSlim(false);

        var t1 = Task.Run(async () => { gate.Wait(); return await AcceptanceApp.Confirm(s1, q1); });
        var t2 = Task.Run(async () => { gate.Wait(); return await AcceptanceApp.Confirm(s2, q2); });
        gate.Set();
        var results = await Task.WhenAll(t1, t2);

        Assert.True(round > 0);
        Assert.Single(results, r => r.Status == HttpStatusCode.OK);
        var loser = Assert.Single(results, r => r.Status != HttpStatusCode.OK);
        Assert.Equal(HttpStatusCode.Conflict, loser.Status);
        Assert.Equal("INSUFFICIENT_CREDIT", loser.Code);
        Assert.Equal("PAYER", loser.Context("scope"));
        Assert.Equal(3_000_000, app.Scalar("SELECT reserved_cents + used_cents FROM payers"));
        Assert.Equal(2_000_000, app.Scalar("SELECT limit_cents - reserved_cents - used_cents FROM payers"));
        Assert.Equal(1, app.Scalar("SELECT COUNT(*) FROM negotiation_items WHERE is_active = 1"));
        Assert.Equal(1, app.Scalar("SELECT COUNT(*) FROM negotiations WHERE status = 'QUOTED'")); // la perdedora hace rollback y sigue QUOTED (errors.md, INSUFFICIENT_CREDIT)
    }

    [Fact(Skip = Pending.Be3)]
    public async Task Confirm_SecondQuoteOfAnInvoiceAlreadyReserved_IsRejectedByRevalidation()
    {
        var s1 = await _app.LoginAsync(AcceptanceApp.Supplier1);
        var a = await AcceptanceApp.Simulate(s1, "INV-001");
        var b = await AcceptanceApp.Simulate(s1, "INV-001");
        Assert.Equal(HttpStatusCode.OK, (await AcceptanceApp.Confirm(s1, a)).Status);

        var second = await AcceptanceApp.Confirm(s1, b);

        Assert.Equal(HttpStatusCode.UnprocessableEntity, second.Status);
        Assert.Equal("INVOICES_NOT_ELIGIBLE", second.Code);
        Assert.Contains(second.Json.GetProperty("invoices").EnumerateArray(),
            e => e.GetProperty("invoiceId").GetString() == "INV-001"
                 && e.GetProperty("code").GetString() == "IN_ACTIVE_NEGOTIATION");
        Assert.Equal(1_000_000, PayerHeld());
        Assert.Equal(1, _app.Scalar("SELECT COUNT(*) FROM negotiation_items WHERE is_active = 1"));
    }

    [Fact(Skip = Pending.Be3)]
    public async Task Es10_CancelAQuotedNegotiation_Returns409TransitionNotAllowedWithoutChanges()
    {
        var s1 = await _app.LoginAsync(AcceptanceApp.Supplier1);
        var id = await AcceptanceApp.Simulate(s1, "INV-001");

        var r = await s1.Post($"/api/v1/negotiations/{id}/cancel");

        Assert.Equal(HttpStatusCode.Conflict, r.Status);
        Assert.Equal("TRANSITION_NOT_ALLOWED", r.Code);
        Assert.Equal("CANCEL", r.Context("action"));
        Assert.Equal("QUOTED", r.Context("currentStatus"));
        Assert.Equal(1, _app.Scalar($"SELECT COUNT(*) FROM negotiations WHERE id = '{id}' AND status = 'QUOTED'"));
        Assert.Equal(0, PayerHeld());
    }

    [Fact(Skip = Pending.Be3)]
    public async Task Es11_ForeignNegotiation_LooksTheSameAsAMissingOne()
    {
        var s1 = await _app.LoginAsync(AcceptanceApp.Supplier1);
        var s2 = await _app.LoginAsync(AcceptanceApp.Supplier2);
        var id = await AcceptanceApp.Simulate(s1, "INV-001");

        var foreign = await s2.Get($"/api/v1/negotiations/{id}");
        var missing = await s2.Get($"/api/v1/negotiations/{Guid.NewGuid()}");
        var foreignConfirm = await AcceptanceApp.Confirm(s2, id);
        var foreignCancel = await s2.Post($"/api/v1/negotiations/{id}/cancel");

        foreach (var r in new[] { foreign, foreignConfirm, foreignCancel })
        {
            Assert.Equal(HttpStatusCode.NotFound, r.Status);
            Assert.Equal(missing.Code, r.Code);
            Assert.Equal(missing.Str("message"), r.Str("message"));
        }

        Assert.Equal("NOT_FOUND", missing.Code);
        Assert.Equal(0, PayerHeld());
    }

    [Fact(Skip = Pending.Be3)]
    public async Task Negotiations_List_SupplierSeesOnlyItsOwnOperatorSeesAll()
    {
        var s1 = await _app.LoginAsync(AcceptanceApp.Supplier1);
        var s2 = await _app.LoginAsync(AcceptanceApp.Supplier2);
        var op = await _app.LoginAsync(AcceptanceApp.Operator);
        await AcceptanceApp.Simulate(s1, "INV-001");
        await AcceptanceApp.Simulate(s2, "INV-010");

        var own = await s1.Get("/api/v1/negotiations?page=1&pageSize=20");
        var all = await op.Get("/api/v1/negotiations?page=1&pageSize=20");

        Assert.Equal(1, own.Json.GetProperty("totalItems").GetInt32());
        Assert.All(own.Json.GetProperty("items").EnumerateArray(), e => Assert.Equal("S-001", e.GetProperty("supplierId").GetString()));
        Assert.Equal(2, all.Json.GetProperty("totalItems").GetInt32());
    }

    // RF-X1 (extensión SUP-21): límite propio por proveedor.

    [Fact(Skip = Pending.Be3)]
    public async Task RfX1_SupplierCallsOperatorRoute_Returns403AndNothingChanges()
    {
        var s1 = await _app.LoginAsync(AcceptanceApp.Supplier1);

        var r = await s1.Put("/api/v1/suppliers/S-001/credit-limit", new { limit = "999999.00" });

        Assert.Equal(HttpStatusCode.Forbidden, r.Status);
        Assert.Equal("FORBIDDEN", r.Code);
        Assert.Equal(0, _app.Scalar("SELECT COUNT(*) FROM suppliers WHERE limit_cents IS NOT NULL"));
    }

    [Fact(Skip = Pending.Be3)]
    public async Task RfX1_OperatorSetsLimit_ConfirmBeyondSupplierLimitReturnsInsufficientCreditScopeSupplier()
    {
        var op = await _app.LoginAsync(AcceptanceApp.Operator);
        var s1 = await _app.LoginAsync(AcceptanceApp.Supplier1);
        var set = await op.Put("/api/v1/suppliers/S-001/credit-limit", new { limit = "5000.00" });
        var id = await AcceptanceApp.Simulate(s1, "INV-001"); // 10.000,00 > 5.000,00

        var r = await AcceptanceApp.Confirm(s1, id);

        Assert.Equal(HttpStatusCode.OK, set.Status);
        Assert.Equal("5000.00", set.Str("limit"));
        Assert.Equal(HttpStatusCode.Conflict, r.Status);
        Assert.Equal("INSUFFICIENT_CREDIT", r.Code);
        Assert.Equal("SUPPLIER", r.Context("scope"));
        Assert.Equal(0, PayerHeld());
        Assert.Equal(0, _app.Scalar("SELECT COUNT(*) FROM negotiation_items WHERE is_active = 1"));
    }

    [Fact(Skip = Pending.Be3)]
    public async Task RfX1_WithoutIdempotencyKey_Returns400KeyRequired()
    {
        var op = await _app.LoginAsync(AcceptanceApp.Operator);

        var r = await op.Send(HttpMethod.Put, "/api/v1/suppliers/S-001/credit-limit", new { limit = "5000.00" }, key: null);

        Assert.Equal(HttpStatusCode.BadRequest, r.Status);
        Assert.Equal("IDEMPOTENCY_KEY_REQUIRED", r.Code);
    }
}
