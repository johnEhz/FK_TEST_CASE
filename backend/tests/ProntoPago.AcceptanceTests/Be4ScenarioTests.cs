using System.Net;
using System.Text.Json;

namespace ProntoPago.AcceptanceTests;

/// <summary>
/// Escenarios que necesitan el worker, la tesorerÃ­a simulada y los ganchos /dev (BE-4): ES-01 completo, ES-06..ES-09,
/// ES-10 (b) y (c), ES-11 (token vencido) y ES-12. Se ejecutan en Development con Dev:EnableHooks, reloj 2026-03-02T10:00:00-05:00.
/// SuposiciÃ³n: los reintentos con espera creciente terminan en menos de 60 s con la configuraciÃ³n por defecto; si BE-4 expone una
/// clave de configuraciÃ³n para acortar la espera, pÃ¡sela en el constructor de AcceptanceApp.
/// </summary>
public sealed class Be4ScenarioTests : IDisposable
{
    private readonly AcceptanceApp _app = new(devHooks: true);

    public void Dispose() => _app.Dispose();

    private static IEnumerable<JsonElement> Events(Resp negotiation, string type) =>
        negotiation.Json.GetProperty("timeline").EnumerateArray().Where(e => e.GetProperty("type").GetString() == type);

    private static string? Outcome(JsonElement e) =>
        e.TryGetProperty("outcome", out var o) && o.ValueKind == JsonValueKind.String ? o.GetString() : null;

    private async Task<(Api S1, Api Op)> LoginBothAsync() =>
        (await _app.LoginAsync(AcceptanceApp.Supplier1), await _app.LoginAsync(AcceptanceApp.Operator));

    private static async Task<JsonElement> PaymentsAsync(Api op)
    {
        var r = await op.Get("/api/v1/dev/treasury/payments");
        Assert.Equal(HttpStatusCode.OK, r.Status);
        return r.Json;
    }

    private async Task<string> ConfirmedAsync(Api s1, string mode, int? failures, params string[] invoices)
    {
        var op = await _app.LoginAsync(AcceptanceApp.Operator);
        Assert.Equal(HttpStatusCode.OK, (await AcceptanceApp.SetTreasury(op, mode, failures)).Status);
        var id = await AcceptanceApp.Simulate(s1, invoices);
        Assert.Equal(HttpStatusCode.OK, (await AcceptanceApp.Confirm(s1, id)).Status);
        return id;
    }

    [Fact]
    public async Task Es01_ValidBatchWithTreasuryOk_EndsDisbursedWithOnePaymentAndCreditUsed()
    {
        var (s1, op) = await LoginBothAsync();
        var id = await ConfirmedAsync(s1, "OK", null, "INV-001", "INV-002", "INV-004");

        var done = await AcceptanceApp.WaitForStatus(s1, id, "DISBURSED");

        var payments = await PaymentsAsync(op);
        Assert.Equal(1, payments.GetArrayLength());
        Assert.Equal("12485.50", payments[0].GetProperty("amount").GetString());
        Assert.Equal(done.Str("paymentReference"), payments[0].GetProperty("reference").GetString());
        var payer = (await op.Get("/api/v1/credit")).Json.GetProperty("payer");
        Assert.Equal("12700.50", payer.GetProperty("used").GetString());
        Assert.Equal("0.00", payer.GetProperty("reserved").GetString());
        Assert.Equal("37299.50", payer.GetProperty("available").GetString());
        Assert.Equal(3, _app.Scalar("SELECT COUNT(*) FROM invoices WHERE status = 'NEGOTIATED' AND id IN ('INV-001','INV-002','INV-004')"));
        Assert.Contains(Events(done, "STATE_CHANGE"), e => e.GetProperty("toStatus").GetString() == "DISBURSED");
    }

    [Fact]
    public async Task Es06_TransientErrorTwice_DisbursesOnTheThirdAttemptWithOnePayment()
    {
        var (s1, op) = await LoginBothAsync();
        var id = await ConfirmedAsync(s1, "TRANSIENT_ERROR", 2, "INV-002");

        var done = await AcceptanceApp.WaitForStatus(s1, id, "DISBURSED", TimeSpan.FromSeconds(90));

        var attempts = Events(done, "PAYMENT_ATTEMPT").ToList();
        Assert.Equal(2, attempts.Count(e => Outcome(e) == "TRANSIENT_ERROR"));
        Assert.Single(attempts, e => Outcome(e) is "OK" or "PAID");
        Assert.Equal(1, (await PaymentsAsync(op)).GetArrayLength());
    }

    [Fact]
    public async Task Es07_TimeoutAfterSuccess_DoesNotPayTwiceAndTimelineShowsAmbiguityAndResolution()
    {
        var (s1, op) = await LoginBothAsync();
        var id = await ConfirmedAsync(s1, "TIMEOUT_AFTER_SUCCESS", null, "INV-002");

        var done = await AcceptanceApp.WaitForStatus(s1, id, "DISBURSED", TimeSpan.FromSeconds(90));

        Assert.Equal(1, (await PaymentsAsync(op)).GetArrayLength());
        var detected = Events(done, "AMBIGUITY_DETECTED").Single().GetProperty("sequence").GetInt32();
        var resolved = Events(done, "AMBIGUITY_RESOLVED").Single().GetProperty("sequence").GetInt32();
        // La consulta por referencia que confirma el pago se registra en el propio AMBIGUITY_RESOLVED (outcome PAID); TREASURY_QUERY solo aparece si tesorería no responde.
        Assert.True(detected < resolved, "La ambigüedad se detecta antes de resolverse.");
        Assert.Equal("PAID", Outcome(Events(done, "AMBIGUITY_RESOLVED").Single()));
        Assert.False(done.Json.GetProperty("paymentUnconfirmed").GetBoolean());
    }

    [Fact]
    public async Task Es08_PermanentRejection_FailsKeepingCreditThenOperatorCloseReleasesEverything()
    {
        var (s1, op) = await LoginBothAsync();
        var id = await ConfirmedAsync(s1, "PERMANENT_REJECTION", null, "INV-002");

        var failed = await AcceptanceApp.WaitForStatus(s1, id, "DISBURSEMENT_FAILED", TimeSpan.FromSeconds(90));

        Assert.Single(Events(failed, "PAYMENT_ATTEMPT")); // un rechazo definitivo no se reintenta (RN-16)
        Assert.Equal(0, (await PaymentsAsync(op)).GetArrayLength());
        Assert.Equal(250_050, _app.Scalar("SELECT reserved_cents FROM payers")); // RN-14: sigue reservado
        Assert.Equal(1, _app.Scalar("SELECT COUNT(*) FROM invoices WHERE id = 'INV-002' AND status = 'RESERVED'"));

        var closed = await op.Post($"/api/v1/negotiations/{id}/close");

        Assert.Equal(HttpStatusCode.OK, closed.Status);
        Assert.Equal("CLOSED", closed.Str("status"));
        Assert.Equal(0, _app.Scalar("SELECT reserved_cents + used_cents FROM payers"));
        Assert.Equal(1, _app.Scalar("SELECT COUNT(*) FROM invoices WHERE id = 'INV-002' AND status = 'AVAILABLE'"));
        Assert.Equal(0, _app.Scalar("SELECT COUNT(*) FROM negotiation_items WHERE is_active = true"));
    }

    [Fact]
    public async Task Es09_DisbursementMessageDeliveredTwice_DoesNotPayOrChangeState()
    {
        var (s1, op) = await LoginBothAsync();
        var id = await ConfirmedAsync(s1, "OK", null, "INV-002");
        var done = await AcceptanceApp.WaitForStatus(s1, id, "DISBURSED");
        var before = done.Json.GetProperty("timeline").GetArrayLength();

        var republish = await op.Post($"/api/v1/dev/negotiations/{id}/republish-disbursement");
        await Task.Delay(TimeSpan.FromSeconds(5)); // el consumidor del worker procesa el duplicado
        var after = await s1.Get($"/api/v1/negotiations/{id}");

        Assert.Equal(HttpStatusCode.Accepted, republish.Status);
        Assert.Equal("DISBURSED", after.Str("status"));
        Assert.Equal(1, (await PaymentsAsync(op)).GetArrayLength());
        Assert.Equal(before, after.Json.GetProperty("timeline").GetArrayLength());
        Assert.Equal(250_050, _app.Scalar("SELECT used_cents FROM payers")); // 2.500,50 utilizado una sola vez
    }

    [Fact]
    public async Task Es10_ThreeRejectionsAreDistinguishable()
    {
        var (s1, op) = await LoginBothAsync();
        var id = await ConfirmedAsync(s1, "OK", null, "INV-002");
        await AcceptanceApp.WaitForStatus(s1, id, "DISBURSED");
        var snapshot = (await s1.Get($"/api/v1/negotiations/{id}")).Json.GetRawText(); // sin meta: el correlationId cambia por solicitud

        var cancel = await s1.Post($"/api/v1/negotiations/{id}/cancel");      // (a) cancelar una DISBURSED
        var retry = await op.Post($"/api/v1/negotiations/{id}/retry");        // (b) reintentar una que no fallÃ³
        var supplierRetry = await s1.Post($"/api/v1/negotiations/{id}/retry"); // (c) proveedor en ruta de operador

        Assert.Equal(HttpStatusCode.Conflict, cancel.Status);
        Assert.Equal("TRANSITION_NOT_ALLOWED", cancel.Code);
        Assert.Equal("CANCEL", cancel.Context("action"));
        Assert.Equal("DISBURSED", cancel.Context("currentStatus"));
        Assert.Equal(HttpStatusCode.Conflict, retry.Status);
        Assert.Equal("TRANSITION_NOT_ALLOWED", retry.Code);
        Assert.Equal("RETRY", retry.Context("action"));
        Assert.Equal(HttpStatusCode.Forbidden, supplierRetry.Status);
        Assert.Equal("FORBIDDEN", supplierRetry.Code);
        Assert.Equal(3, new[] { cancel.Context("action"), retry.Context("action"), supplierRetry.Code }.Distinct().Count());
        var after = await s1.Get($"/api/v1/negotiations/{id}");
        Assert.Equal(snapshot, after.Json.GetRawText()); // sin cambios, ni siquiera en la lÃ­nea de tiempo
    }

    [Fact]
    public async Task Es10_RetryFromOperatorOnFailedNegotiation_StartsANewCycle()
    {
        var (s1, op) = await LoginBothAsync();
        var id = await ConfirmedAsync(s1, "PERMANENT_REJECTION", null, "INV-002");
        await AcceptanceApp.WaitForStatus(s1, id, "DISBURSEMENT_FAILED", TimeSpan.FromSeconds(90));
        Assert.Equal(HttpStatusCode.OK, (await AcceptanceApp.SetTreasury(op, "OK")).Status);

        var retry = await op.Post($"/api/v1/negotiations/{id}/retry");

        Assert.Equal(HttpStatusCode.OK, retry.Status);
        var done = await AcceptanceApp.WaitForStatus(s1, id, "DISBURSED", TimeSpan.FromSeconds(90));
        Assert.Equal(2, done.Json.GetProperty("disbursementCycle").GetInt32());
        Assert.Equal(1, (await PaymentsAsync(op)).GetArrayLength());
    }

    [Fact]
    public async Task Es11_ExpiredToken_GetsTheSame401AsNoToken()
    {
        var (s1, op) = await LoginBothAsync();
        Assert.Equal(HttpStatusCode.OK, (await AcceptanceApp.SetClock(op, "2026-03-02T12:00:00-05:00")).Status); // token de 60 min vencido

        var expired = await s1.Get("/api/v1/invoices");
        var none = await _app.Anonymous().Get("/api/v1/invoices");

        Assert.Equal(HttpStatusCode.Unauthorized, expired.Status);
        Assert.Equal("UNAUTHENTICATED", expired.Code);
        Assert.Equal(none.Str("message"), expired.Str("message")); // sin pista de la causa
    }

    [Fact]
    public async Task Es12_ConfirmAnExpiredQuote_Returns409QuoteExpiredWithoutEffects()
    {
        var (s1, op) = await LoginBothAsync();
        var id = await AcceptanceApp.Simulate(s1, "INV-002");
        Assert.Equal(HttpStatusCode.OK, (await AcceptanceApp.SetClock(op, "2026-03-02T10:16:00-05:00")).Status);
        var key = Api.NewKey("es12");

        var r = await AcceptanceApp.Confirm(s1, id, key);
        var replay = await AcceptanceApp.Confirm(s1, id, key);

        Assert.Equal(HttpStatusCode.Conflict, r.Status);
        Assert.Equal("QUOTE_EXPIRED", r.Code);
        Assert.Equal(r.Raw, replay.Raw);
        Assert.Equal(0, _app.Scalar("SELECT reserved_cents + used_cents FROM payers"));
        Assert.Equal(1, _app.Scalar("SELECT COUNT(*) FROM invoices WHERE id = 'INV-002' AND status = 'AVAILABLE'"));
        Assert.Equal(0, _app.Scalar("SELECT COUNT(*) FROM negotiation_items WHERE is_active = true"));
        Assert.Equal("EXPIRED", (await s1.Get($"/api/v1/negotiations/{id}")).Str("status"));
    }

    [Fact]
    public async Task Es12_QuoteAt2359_ExpiresAtMidnightAndCannotBeConfirmedAfterwards()
    {
        var (s1, op) = await LoginBothAsync();
        Assert.Equal(HttpStatusCode.OK, (await AcceptanceApp.SetClock(op, "2026-03-02T23:59:00-05:00")).Status);
        s1 = await _app.LoginAsync(AcceptanceApp.Supplier1); // el JWT dura 60 min según el reloj de negocio; se vuelve a ingresar tras mover el reloj
        op = await _app.LoginAsync(AcceptanceApp.Operator);
        var created = await s1.Post("/api/v1/negotiations/simulate", new { invoiceIds = new[] { "INV-002" } });
        Assert.Equal(DateTimeOffset.Parse("2026-03-03T00:00:00-05:00"), DateTimeOffset.Parse(created.Str("expiresAt")));
        Assert.Equal(HttpStatusCode.OK, (await AcceptanceApp.SetClock(op, "2026-03-03T00:00:00-05:00")).Status);
        s1 = await _app.LoginAsync(AcceptanceApp.Supplier1);

        var r = await AcceptanceApp.Confirm(s1, created.Str("id"));

        Assert.Equal("QUOTE_EXPIRED", r.Code);
    }

    [Fact]
    public async Task DevHooks_OutsideDevelopment_AreClosedWhileOpenInDevelopment()
    {
        using var closed = new AcceptanceApp(devHooks: false);
        var op = await closed.LoginAsync(AcceptanceApp.Operator);

        var shut = await AcceptanceApp.SetClock(op, AcceptanceApp.RefClock);
        var shutTreasury = await AcceptanceApp.SetTreasury(op, "OK");
        var shutReset = await op.Post("/api/v1/dev/reset");
        var control = await AcceptanceApp.SetClock(await _app.LoginAsync(AcceptanceApp.Operator), AcceptanceApp.RefClock);

        Assert.Equal(HttpStatusCode.NotFound, shut.Status);
        Assert.Equal(HttpStatusCode.NotFound, shutTreasury.Status);
        Assert.Equal(HttpStatusCode.NotFound, shutReset.Status);
        Assert.Equal(HttpStatusCode.OK, control.Status); // la misma ruta existe en Development: el 404 anterior no es una ruta ausente
    }

    [Fact]
    public async Task DevHooks_RequireOperatorAndIdempotencyKey()
    {
        var s1 = await _app.LoginAsync(AcceptanceApp.Supplier1);
        var op = await _app.LoginAsync(AcceptanceApp.Operator);

        var asSupplier = await AcceptanceApp.SetTreasury(s1, "OK");
        var noKey = await op.Send(HttpMethod.Put, "/api/v1/dev/treasury", new { mode = "OK" }, key: null);

        Assert.Equal(HttpStatusCode.Forbidden, asSupplier.Status);
        Assert.Equal(HttpStatusCode.BadRequest, noKey.Status);
        Assert.Equal("IDEMPOTENCY_KEY_REQUIRED", noKey.Code);
    }

    [Fact(Skip = "Cubierta en IntegrationTests: DisbursementRecoveryTests.UnknownResult_QueryWithoutAnswer_NeverPaysBlindAndLaterRetryResolvesToDisbursed (necesita un doble de ITreasuryGateway dentro del proceso)")]
    public Task Es07_TreasuryDoesNotAnswerTheStatusQuery_StaysUnknownAndNeverPaysAgain() =>
        Pending.NotImplemented(
            "Registrar un ITreasuryGateway falso que (1) lance timeout en Pay y (2) lance timeout en Query. " +
            "Esperado: RN-17, sin segundo pago; paymentUnconfirmed = true; la lÃ­nea de tiempo registra AMBIGUITY_DETECTED " +
            "sin AMBIGUITY_RESOLVED; el cupo sigue reservado; al volver la consulta se resuelve sin pagar de nuevo.");

    [Fact(Skip = "Cubierta en IntegrationTests: DisbursementRecoveryTests.Restart_AfterPayingBeforeRecording_ResumesQueriesFirstAndDoesNotPayAgain (necesita reiniciar el host con un worker detenible)")]
    public Task Restart_InTheMiddleOfDisbursement_ResolvesAmbiguityFirstAndPaysAtMostOnce() =>
        Pending.NotImplemented(
            "Con TIMEOUT_AFTER_SUCCESS, detener el host tras el primer intento, levantar otro sobre el mismo archivo y comprobar " +
            "RESUMED_AFTER_RESTART, un solo pago y DISBURSED.");
}

