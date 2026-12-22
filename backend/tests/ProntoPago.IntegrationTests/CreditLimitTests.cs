using System.Net;
using System.Net.Http.Json;

namespace ProntoPago.IntegrationTests;

/// <summary>RF-X1 / SUP-22: límite propio por proveedor. Solo OPERATOR, límite >= reservado + utilizado, Idempotency-Key y auditoría.</summary>
public sealed class CreditLimitTests : DisbursementHarness
{
    private static Task<HttpResponseMessage> PutLimit(HttpClient c, string supplier, object body, bool withKey = true)
    {
        var r = new HttpRequestMessage(HttpMethod.Put, $"/api/v1/suppliers/{supplier}/credit-limit") { Content = JsonContent.Create(body) };
        if (withKey)
        {
            r.Headers.Add("Idempotency-Key", Key());
        }

        return c.SendAsync(r);
    }

    [Fact]
    public async Task SetLimit_Supplier_Returns403()
    {
        var app = Start(worker: false);
        var supplier = await app.ClientAsync("proveedor1@demo.test");

        Assert.Equal(HttpStatusCode.Forbidden, (await PutLimit(supplier, "S-001", new { limit = "20000.00" })).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await PutLimit(supplier, "S-002", new { limit = "20000.00" })).StatusCode);
        Assert.Equal(0, Scalar(app, "SELECT COUNT(*) FROM suppliers WHERE limit_cents IS NOT NULL"));
    }

    [Fact]
    public async Task SetLimit_Operator_AssignsAuditsAndLimitsConfirmation()
    {
        var app = Start(worker: false);
        var op = await app.ClientAsync("operador@demo.test");
        var supplier = await app.ClientAsync("proveedor1@demo.test");

        var response = await PutLimit(op, "S-001", new { limit = "5000.00" });
        var json = await Json(response);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("S-001", json.GetProperty("supplierId").GetString());
        Assert.Equal("5000.00", json.GetProperty("limit").GetString());
        Assert.Equal("5000.00", json.GetProperty("available").GetString());
        Assert.Equal(1, Scalar(app, "SELECT COUNT(*) FROM audit_log WHERE kind = 'CREDIT_LIMIT_ASSIGNED' AND actor = 'OPERATOR:U-003' AND supplier_id = 'S-001'"));

        var id = (await Json(await Send(supplier, HttpMethod.Post, "/api/v1/negotiations/simulate", new { invoiceIds = new[] { "INV-001" } })))
            .GetProperty("id").GetString();
        var confirm = await Send(supplier, HttpMethod.Post, $"/api/v1/negotiations/{id}/confirm");
        var error = await Json(confirm);
        Assert.Equal(HttpStatusCode.Conflict, confirm.StatusCode);
        Assert.Equal("INSUFFICIENT_CREDIT", error.GetProperty("code").GetString());
        Assert.Equal("SUPPLIER", error.GetProperty("context").GetProperty("scope").GetString());
        Assert.Equal(0, Scalar(app, "SELECT reserved_cents FROM payers"));
    }

    [Fact]
    public async Task Confirm_SupplierWithOwnLimit_AuditsBothCreditMovements()
    {
        var app = Start(worker: false);
        var op = await app.ClientAsync("operador@demo.test");
        var supplier = await app.ClientAsync("proveedor1@demo.test");
        await PutLimit(op, "S-001", new { limit = "20000.00" });

        await ConfirmedAsync(supplier, "INV-002");

        Assert.Equal(2, Scalar(app, "SELECT COUNT(*) FROM audit_log WHERE credit_movement = 'RESERVE'")); // B-05: con límite propio se audita también el proveedor
    }

    [Fact]
    public async Task SetLimit_BelowReservedPlusUsed_Returns400AndChangesNothing()
    {
        var app = Start(worker: false);
        var op = await app.ClientAsync("operador@demo.test");
        var supplier = await app.ClientAsync("proveedor1@demo.test");
        await ConfirmedAsync(supplier, "INV-001"); // reserva 10.000,00

        var response = await PutLimit(op, "S-001", new { limit = "9999.99" });
        var json = await Json(response);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("VALIDATION_ERROR", json.GetProperty("code").GetString());
        Assert.Equal("limit", json.GetProperty("fields")[0].GetProperty("field").GetString());
        Assert.Equal(0, Scalar(app, "SELECT COUNT(*) FROM suppliers WHERE limit_cents IS NOT NULL"));
        Assert.Equal(HttpStatusCode.OK, (await PutLimit(op, "S-001", new { limit = "10000.00" })).StatusCode); // igual a lo reservado: permitido
    }

    [Fact]
    public async Task SetLimit_Null_RemovesLimit()
    {
        var app = Start(worker: false);
        var op = await app.ClientAsync("operador@demo.test");
        await PutLimit(op, "S-001", new { limit = "5000.00" });

        var json = await Json(await PutLimit(op, "S-001", new { limit = (string?)null }));

        Assert.Equal(System.Text.Json.JsonValueKind.Null, json.GetProperty("limit").ValueKind);
        Assert.Equal(0, Scalar(app, "SELECT COUNT(*) FROM suppliers WHERE limit_cents IS NOT NULL"));
    }

    [Fact]
    public async Task SetLimit_InvalidRequests_AreRejected()
    {
        var app = Start(worker: false);
        var op = await app.ClientAsync("operador@demo.test");

        Assert.Equal(HttpStatusCode.BadRequest, (await PutLimit(op, "S-001", new { })).StatusCode); // limit es obligatorio
        Assert.Equal(HttpStatusCode.BadRequest, (await PutLimit(op, "S-001", new { limit = "20000" })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await PutLimit(op, "S-001", new { limit = "20000.00", status = "X" })).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await PutLimit(op, "S-999", new { limit = "20000.00" })).StatusCode);
        var withoutKey = await PutLimit(op, "S-001", new { limit = "20000.00" }, withKey: false);
        Assert.Equal(HttpStatusCode.BadRequest, withoutKey.StatusCode);
        Assert.Equal("IDEMPOTENCY_KEY_REQUIRED", (await Json(withoutKey)).GetProperty("code").GetString());
    }
}
