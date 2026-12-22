using System.Net;

namespace ProntoPago.IntegrationTests;

/// <summary>ES-06..ES-10 y RF-09 con el worker real (RN-15, RN-16).</summary>
public sealed class DisbursementTests : DisbursementHarness
{
    [Fact]
    public async Task Es06_TransientErrors_PaysOnThirdAttemptWithOnePayment()
    {
        var app = Start();
        var supplier = await app.ClientAsync("proveedor1@demo.test");
        var op = await app.ClientAsync("operador@demo.test");
        await SetTreasuryAsync(op, "TRANSIENT_ERROR", 2);

        var id = await ConfirmedAsync(supplier, "INV-002");
        var done = await WaitForAsync(supplier, id, "DISBURSED");

        var attempts = Events(done, "PAYMENT_ATTEMPT").Select(e => e.GetProperty("outcome").GetString()).ToList();
        Assert.Equal(["TRANSIENT_ERROR", "TRANSIENT_ERROR", "OK"], attempts);
        Assert.Equal(1, await PaymentCountAsync(op));
        Assert.Equal(0, Scalar(app, "SELECT reserved_cents FROM payers"));
        Assert.Equal(250050, Scalar(app, "SELECT used_cents FROM payers")); // RN-14: el cupo pasa a utilizado
        Assert.Equal(1, Scalar(app, "SELECT COUNT(*) FROM invoices WHERE id = 'INV-002' AND status = 'NEGOTIATED'"));
        var sequences = done.GetProperty("timeline").EnumerateArray().Select(e => e.GetProperty("sequence").GetInt32()).ToList();
        Assert.Equal(Enumerable.Range(1, sequences.Count), sequences);
    }

    [Fact]
    public async Task Es07_TimeoutAfterSuccess_ResolvesByQueryWithoutSecondPayment()
    {
        var app = Start();
        var supplier = await app.ClientAsync("proveedor1@demo.test");
        var op = await app.ClientAsync("operador@demo.test");
        await SetTreasuryAsync(op, "TIMEOUT_AFTER_SUCCESS");

        var id = await ConfirmedAsync(supplier, "INV-002");
        var done = await WaitForAsync(supplier, id, "DISBURSED");

        Assert.Single(Events(done, "AMBIGUITY_DETECTED"));
        var resolved = Assert.Single(Events(done, "AMBIGUITY_RESOLVED"));
        Assert.Equal("PAID", resolved.GetProperty("outcome").GetString());
        Assert.Equal(1, await PaymentCountAsync(op));
        Assert.Single(Events(done, "PAYMENT_ATTEMPT"));
    }

    [Fact]
    public async Task Es08_PermanentRejection_FailsWithoutRetryAndCloseReleasesEverything()
    {
        var app = Start();
        var supplier = await app.ClientAsync("proveedor1@demo.test");
        var op = await app.ClientAsync("operador@demo.test");
        await SetTreasuryAsync(op, "PERMANENT_REJECTION");

        var id = await ConfirmedAsync(supplier, "INV-001");
        var failed = await WaitForAsync(supplier, id, "DISBURSEMENT_FAILED");

        Assert.Single(Events(failed, "PAYMENT_ATTEMPT"));
        Assert.False(failed.GetProperty("paymentUnconfirmed").GetBoolean());
        Assert.Equal(1000000, Scalar(app, "SELECT reserved_cents FROM payers"));

        var closed = await Send(op, HttpMethod.Post, $"/api/v1/negotiations/{id}/close");
        Assert.Equal(HttpStatusCode.OK, closed.StatusCode);
        Assert.Equal("CLOSED", (await Json(closed)).GetProperty("status").GetString());
        Assert.Equal(0, Scalar(app, "SELECT reserved_cents FROM payers"));
        Assert.Equal(0, Scalar(app, "SELECT reserved_cents FROM suppliers WHERE id = 'S-001'"));
        Assert.Equal(1, Scalar(app, "SELECT COUNT(*) FROM invoices WHERE id = 'INV-001' AND status = 'AVAILABLE'"));
        Assert.Equal(0, await PaymentCountAsync(op));
    }

    [Fact]
    public async Task Es09_RepublishedMessages_DoNotPayTwiceNorDuplicateEvents()
    {
        var app = Start(extra: new() { ["Worker:InitialDelaySeconds"] = "1" });
        var supplier = await app.ClientAsync("proveedor1@demo.test");
        var op = await app.ClientAsync("operador@demo.test");

        var id = await ConfirmedAsync(supplier, "INV-002");
        Assert.Equal(HttpStatusCode.Accepted, (await Send(op, HttpMethod.Post, $"/api/v1/dev/negotiations/{id}/republish-disbursement")).StatusCode);
        Assert.Equal(HttpStatusCode.Accepted, (await Send(op, HttpMethod.Post, $"/api/v1/dev/negotiations/{id}/republish-disbursement")).StatusCode);
        await WaitForAsync(supplier, id, "DISBURSED");
        await Task.Delay(300);
        await Send(op, HttpMethod.Post, $"/api/v1/dev/negotiations/{id}/republish-disbursement"); // y otra vez ya pagada
        await Task.Delay(1600); // Worker:InitialDelaySeconds = 1 también retrasa el mensaje repetido

        var done = await Json(await supplier.GetAsync($"/api/v1/negotiations/{id}"));
        Assert.Equal("DISBURSED", done.GetProperty("status").GetString());
        Assert.Equal(1, await PaymentCountAsync(op));
        Assert.Single(Events(done, "PAYMENT_ATTEMPT"));
        Assert.Single(Events(done, "STATE_CHANGE"), e => e.GetProperty("toStatus").GetString() == "DISBURSED");
        Assert.Equal(0, Scalar(app, "SELECT COUNT(*) FROM outbox WHERE status = 'PENDING'"));
    }

    [Fact]
    public async Task Es10_InvalidTransitionsAndRoles_AreDistinguishableAndChangeNothing()
    {
        var app = Start();
        var supplier = await app.ClientAsync("proveedor1@demo.test");
        var op = await app.ClientAsync("operador@demo.test");
        var id = await ConfirmedAsync(supplier, "INV-002");
        await WaitForAsync(supplier, id, "DISBURSED");

        var cancel = await Send(supplier, HttpMethod.Post, $"/api/v1/negotiations/{id}/cancel");
        var cancelJson = await Json(cancel);
        var retry = await Send(op, HttpMethod.Post, $"/api/v1/negotiations/{id}/retry");
        var retryJson = await Json(retry);
        var supplierRetry = await Send(supplier, HttpMethod.Post, $"/api/v1/negotiations/{id}/retry");
        var supplierClose = await Send(supplier, HttpMethod.Post, $"/api/v1/negotiations/{id}/close");

        Assert.Equal(HttpStatusCode.Conflict, cancel.StatusCode);
        Assert.Equal("CANCEL", cancelJson.GetProperty("context").GetProperty("action").GetString());
        Assert.Equal("DISBURSED", cancelJson.GetProperty("context").GetProperty("currentStatus").GetString());
        Assert.Equal(HttpStatusCode.Conflict, retry.StatusCode);
        Assert.Equal("RETRY", retryJson.GetProperty("context").GetProperty("action").GetString());
        Assert.Equal(HttpStatusCode.Forbidden, supplierRetry.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, supplierClose.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await Send(op, HttpMethod.Post, $"/api/v1/negotiations/{Guid.NewGuid()}/retry")).StatusCode);
        Assert.Equal(250050, Scalar(app, "SELECT used_cents FROM payers"));
    }

    [Fact]
    public async Task Retry_AfterRejection_StartsNewCycleWithSameReferenceAndPaysOnce()
    {
        var app = Start();
        var supplier = await app.ClientAsync("proveedor1@demo.test");
        var op = await app.ClientAsync("operador@demo.test");
        await SetTreasuryAsync(op, "PERMANENT_REJECTION");
        var id = await ConfirmedAsync(supplier, "INV-002");
        var failed = await WaitForAsync(supplier, id, "DISBURSEMENT_FAILED");
        var reference = failed.GetProperty("paymentReference").GetString();
        await SetTreasuryAsync(op, "OK");

        var retried = await Send(op, HttpMethod.Post, $"/api/v1/negotiations/{id}/retry");
        var json = await Json(retried);

        Assert.Equal(HttpStatusCode.OK, retried.StatusCode);
        Assert.Equal("DISBURSING", json.GetProperty("status").GetString());
        Assert.Equal(2, json.GetProperty("disbursementCycle").GetInt32());
        var done = await WaitForAsync(supplier, id, "DISBURSED");
        Assert.Equal(reference, done.GetProperty("paymentReference").GetString());
        Assert.Equal(1, await PaymentCountAsync(op));
    }
}
