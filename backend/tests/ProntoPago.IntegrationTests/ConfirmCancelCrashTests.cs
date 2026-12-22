using System.Net;
using Microsoft.Extensions.DependencyInjection;
using ProntoPago.Application.Ports;
using ProntoPago.Infrastructure.Persistence;

namespace ProntoPago.IntegrationTests;

/// <summary>
/// be-3-review M-01: si el middleware cae tras el efecto de confirmar o cancelar, la respuesta ya quedó guardada con los efectos
/// (misma transacción) y la repetición no reserva ni libera de nuevo.
/// </summary>
public sealed class ConfirmCancelCrashTests : DisbursementHarness
{
    private TestApp StartDropping() => Start(
        s => s.AddScoped<IIdempotencyStore>(sp => new CompletionDroppedStore(sp.GetRequiredService<EfIdempotencyStore>())), worker: false);

    private static string StoredStatus(TestApp app, string key) =>
        Convert.ToString(Scalar(app, "SELECT COUNT(*) FROM idempotency_keys WHERE status = 'COMPLETED' AND response_status = 200 AND \"key\" = '" + key + "'"))!;

    [Fact]
    public async Task Confirm_MiddlewareDropsCompletion_ResponseAlreadyStoredAndReplayDoesNotReserveTwice()
    {
        var app = StartDropping();
        var supplier = await app.ClientAsync("proveedor1@demo.test");
        var id = (await Json(await Send(supplier, HttpMethod.Post, "/api/v1/negotiations/simulate", new { invoiceIds = new[] { "INV-001" } })))
            .GetProperty("id").GetString();
        var key = Key();
        HttpRequestMessage Confirm() { var r = new HttpRequestMessage(HttpMethod.Post, $"/api/v1/negotiations/{id}/confirm"); r.Headers.Add("Idempotency-Key", key); return r; }

        var first = await supplier.SendAsync(Confirm());
        var stored = StoredStatus(app, key);
        var second = await supplier.SendAsync(Confirm());

        Assert.Equal(HttpStatusCode.OK, first.StatusCode);
        Assert.Equal("1", stored);
        Assert.Equal(await first.Content.ReadAsStringAsync(), await second.Content.ReadAsStringAsync());
        Assert.Equal("true", second.Headers.GetValues("Idempotent-Replayed").Single());
        Assert.Equal(1000000, Scalar(app, "SELECT reserved_cents FROM payers"));
        Assert.Equal(1, Scalar(app, "SELECT COUNT(*) FROM outbox"));
    }

    [Fact]
    public async Task Cancel_MiddlewareDropsCompletion_ResponseAlreadyStoredAndReplayDoesNotReleaseTwice()
    {
        var app = StartDropping();
        var supplier = await app.ClientAsync("proveedor1@demo.test");
        var id = await ConfirmedAsync(supplier, "INV-001");
        var key = Key();
        HttpRequestMessage Cancel() { var r = new HttpRequestMessage(HttpMethod.Post, $"/api/v1/negotiations/{id}/cancel"); r.Headers.Add("Idempotency-Key", key); return r; }

        var first = await supplier.SendAsync(Cancel());
        var stored = StoredStatus(app, key);
        var second = await supplier.SendAsync(Cancel());

        Assert.Equal(HttpStatusCode.OK, first.StatusCode);
        Assert.Equal("1", stored);
        Assert.Equal(await first.Content.ReadAsStringAsync(), await second.Content.ReadAsStringAsync());
        Assert.Equal("true", second.Headers.GetValues("Idempotent-Replayed").Single());
        Assert.Equal(0, Scalar(app, "SELECT reserved_cents FROM payers"));
        Assert.Equal(1, Scalar(app, "SELECT COUNT(*) FROM audit_log WHERE credit_movement = 'RELEASE'"));
    }
}
