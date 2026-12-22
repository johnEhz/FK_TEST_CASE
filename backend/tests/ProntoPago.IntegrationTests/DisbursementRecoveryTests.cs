using System.Net;
using Microsoft.Extensions.DependencyInjection;
using ProntoPago.Application.Ports;
using ProntoPago.Infrastructure.Disbursement;

namespace ProntoPago.IntegrationTests;

/// <summary>RN-17 (consulta sin respuesta), ADR-009 (reinicio), B-04 y RF-11.</summary>
public sealed class DisbursementRecoveryTests : DisbursementHarness
{
    [Fact]
    public async Task UnknownResult_QueryWithoutAnswer_NeverPaysBlindAndLaterRetryResolvesToDisbursed()
    {
        var gateway = new ScriptedTreasuryGateway { QueryTimesOut = true };
        var app = Start(s => s.AddSingleton<ITreasuryGateway>(gateway));
        var supplier = await app.ClientAsync("proveedor1@demo.test");
        var op = await app.ClientAsync("operador@demo.test");

        var id = await ConfirmedAsync(supplier, "INV-002");
        var failed = await WaitForAsync(supplier, id, "DISBURSEMENT_FAILED");

        Assert.True(failed.GetProperty("paymentUnconfirmed").GetBoolean());
        Assert.Equal(0, gateway.PayCalls); // nunca se paga a ciegas
        Assert.Equal(3, Events(failed, "TREASURY_QUERY").Count());

        var close = await Send(op, HttpMethod.Post, $"/api/v1/negotiations/{id}/close");
        var closeJson = await Json(close);
        Assert.Equal(HttpStatusCode.Conflict, close.StatusCode);
        Assert.Equal("PAYMENT_UNCONFIRMED", closeJson.GetProperty("context").GetProperty("reason").GetString());
        Assert.Equal("CLOSE", closeJson.GetProperty("context").GetProperty("action").GetString());

        gateway.QueryTimesOut = false;
        gateway.Paid = true; // el pago sí se había ejecutado
        Assert.Equal(HttpStatusCode.OK, (await Send(op, HttpMethod.Post, $"/api/v1/negotiations/{id}/retry")).StatusCode);
        var done = await WaitForAsync(supplier, id, "DISBURSED");
        Assert.False(done.GetProperty("paymentUnconfirmed").GetBoolean());
        Assert.Equal(0, gateway.PayCalls);
    }

    [Fact]
    public async Task Close_WhenPaymentAlreadyApplied_IsBlockedWithPaymentApplied()
    {
        var gateway = new ScriptedTreasuryGateway { QueryTimesOut = true };
        var app = Start(s => s.AddSingleton<ITreasuryGateway>(gateway));
        var supplier = await app.ClientAsync("proveedor1@demo.test");
        var op = await app.ClientAsync("operador@demo.test");
        var id = await ConfirmedAsync(supplier, "INV-002");
        await WaitForAsync(supplier, id, "DISBURSEMENT_FAILED");
        gateway.QueryTimesOut = false;
        gateway.Paid = true;

        var close = await Send(op, HttpMethod.Post, $"/api/v1/negotiations/{id}/close");

        Assert.Equal(HttpStatusCode.Conflict, close.StatusCode);
        Assert.Equal("PAYMENT_APPLIED", (await Json(close)).GetProperty("context").GetProperty("reason").GetString());
        Assert.Equal(250050, Scalar(app, "SELECT reserved_cents FROM payers"));
    }

    [Fact]
    public async Task Restart_AfterPayingBeforeRecording_ResumesQueriesFirstAndDoesNotPayAgain()
    {
        var gateway = new ScriptedTreasuryGateway { CrashAfterPaying = true };
        var app = Start(s => s.AddSingleton<ITreasuryGateway>(gateway), new() { ["Worker:LeaseSeconds"] = "1" });
        var supplier = await app.ClientAsync("proveedor1@demo.test");

        var id = await ConfirmedAsync(supplier, "INV-002");
        var deadline = DateTime.UtcNow.AddSeconds(10);
        while (gateway.PayCalls == 0 && DateTime.UtcNow < deadline)
        {
            await Task.Delay(20);
        }

        Assert.Equal(1, gateway.PayCalls); // pagó y el "proceso murió" antes de registrar
        gateway.CrashAfterPaying = false;
        var done = await WaitForAsync(supplier, id, "DISBURSED"); // el arrendamiento vence y se retoma

        Assert.Equal(1, gateway.PayCalls);
        Assert.Single(Events(done, "RESUMED_AFTER_RESTART"));
    }

    [Fact]
    public async Task Consumer_NegotiationCancelledWhileMessagePending_DoesNotPay()
    {
        var gateway = new ScriptedTreasuryGateway();
        var app = Start(s => s.AddSingleton<ITreasuryGateway>(gateway), worker: false);
        var supplier = await app.ClientAsync("proveedor1@demo.test");
        var id = await ConfirmedAsync(supplier, "INV-002");
        Exec(app, $"UPDATE negotiations SET status = 'CANCELLED' WHERE id = '{id}'"); // cancelada con el mensaje aún pendiente (B-04)

        using var scope = app.Services.CreateScope();
        var worked = await scope.ServiceProvider.GetRequiredService<DisbursementProcessor>().RunOnceAsync("test", CancellationToken.None);

        Assert.True(worked);
        Assert.Equal(0, gateway.PayCalls);
        Assert.Equal(0, Scalar(app, "SELECT COUNT(*) FROM outbox WHERE status = 'PENDING'"));
    }

    [Fact]
    public async Task OpenApi_DocumentsRetryAndClose_AndDevRoutesOnlyInDevelopmentWithFlag()
    {
        var dev = Start(worker: false);
        var devDoc = await dev.CreateClient().GetStringAsync("/openapi/v1.json");
        using var plain = new TestApp(extra: new() { ["Dev:EnableHooks"] = "false" }, environment: "Development");
        var plainDoc = await plain.CreateClient().GetStringAsync("/openapi/v1.json");
        var plainClient = await plain.ClientAsync("operador@demo.test");
        using var testing = new TestApp();
        var testingClient = await testing.ClientAsync("operador@demo.test");

        Assert.Contains("/api/v1/negotiations/{negotiationId}/retry", devDoc);
        Assert.Contains("/api/v1/negotiations/{negotiationId}/close", devDoc);
        Assert.Contains("/api/v1/dev/treasury", devDoc);
        Assert.DoesNotContain("/api/v1/dev/", plainDoc);
        Assert.Contains("/api/v1/negotiations/{negotiationId}/retry", plainDoc);
        Assert.Equal(HttpStatusCode.NotFound, (await plainClient.GetAsync("/api/v1/dev/treasury/payments")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await testingClient.GetAsync("/api/v1/dev/treasury/payments")).StatusCode);
    }

    [Fact]
    public async Task DevHooks_RequireOperator()
    {
        var app = Start(worker: false);
        var supplier = await app.ClientAsync("proveedor1@demo.test");

        Assert.Equal(HttpStatusCode.Forbidden, (await supplier.GetAsync("/api/v1/dev/treasury/payments")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await Send(supplier, HttpMethod.Put, "/api/v1/dev/treasury", new { mode = "OK" })).StatusCode);
    }
}
