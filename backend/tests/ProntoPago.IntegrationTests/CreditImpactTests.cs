using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace ProntoPago.IntegrationTests;

/// <summary>ADR-024: creditImpact en la cotizacion QUOTED. El servidor lo calcula desde la base; el cliente solo envia ids.</summary>
public sealed class CreditImpactTests : IDisposable
{
    private readonly TestApp _app = new();

    public void Dispose() => _app.Dispose();

    private static string Key() => "key-" + Guid.NewGuid().ToString("N");

    private static void Exec(TestApp app, string sql)
    {
        using var conn = app.OpenRaw();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = sql;
        cmd.ExecuteNonQuery();
    }

    private static async Task<HttpResponseMessage> SimulateRawAsync(HttpClient client, params string[] ids)
    {
        var r = new HttpRequestMessage(HttpMethod.Post, "/api/v1/negotiations/simulate") { Content = JsonContent.Create(new { invoiceIds = ids }) };
        r.Headers.Add("Idempotency-Key", Key());
        return await client.SendAsync(r);
    }

    private static async Task<JsonElement> SimulateAsync(HttpClient client, params string[] ids)
    {
        var response = await SimulateRawAsync(client, ids);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return await response.ReadJsonAsync();
    }

    private static Task<HttpResponseMessage> ConfirmAsync(HttpClient client, string id)
    {
        var r = new HttpRequestMessage(HttpMethod.Post, $"/api/v1/negotiations/{id}/confirm");
        r.Headers.Add("Idempotency-Key", Key());
        return client.SendAsync(r);
    }

    private static string Money(JsonElement e, string a, string b) => e.GetProperty(a).GetProperty(b).GetString()!;

    [Fact]
    public async Task Simulate_ReturnsServerComputedImpact_WithoutSupplierLimit()
    {
        var client = await _app.ClientAsync("proveedor1@demo.test");

        var quote = await SimulateAsync(client, "INV-001", "INV-002"); // 10.000,00 + 2.500,50
        var impact = quote.GetProperty("creditImpact");

        Assert.Equal("12500.50", impact.GetProperty("toReserve").GetString());
        Assert.Equal(quote.GetProperty("totals").GetProperty("amount").GetString(), impact.GetProperty("toReserve").GetString()); // RN-12: valor, no neto
        Assert.Equal("50000.00", Money(impact, "payer", "availableBefore"));
        Assert.Equal("37499.50", Money(impact, "payer", "availableAfter"));
        Assert.False(impact.GetProperty("payer").TryGetProperty("limit", out _));
        Assert.Equal(JsonValueKind.Null, impact.GetProperty("supplier").ValueKind);
        Assert.True(impact.GetProperty("sufficient").GetBoolean());
        Assert.Equal("0.00", impact.GetProperty("shortfall").GetString());
        Assert.Equal("0.00", Money(impact, "payer", "shortfall"));
        Assert.False(string.IsNullOrEmpty(impact.GetProperty("asOf").GetString()));
    }

    [Fact]
    public async Task Simulate_ReservesNothing_AndAnnexBVectorsDoNotChange()
    {
        var client = await _app.ClientAsync("proveedor1@demo.test");

        var quote = await SimulateAsync(client, "INV-001", "INV-002", "INV-004");

        Assert.Equal("12485.50", quote.GetProperty("totals").GetProperty("net").GetString());
        var credit = await (await client.GetAsync("/api/v1/credit")).ReadJsonAsync();
        Assert.Equal("50000.00", credit.GetProperty("payerAvailable").GetString());
    }

    [Fact]
    public async Task Simulate_WithSupplierLimit_ShowsLimitAndInsufficientWhenItDoesNotFit()
    {
        Exec(_app, "UPDATE suppliers SET limit_cents = 800000 WHERE id = 'S-001'"); // 8.000,00
        var client = await _app.ClientAsync("proveedor1@demo.test");

        var impact = (await SimulateAsync(client, "INV-001")).GetProperty("creditImpact"); // 10.000,00

        Assert.Equal("8000.00", Money(impact, "supplier", "limit"));
        Assert.Equal("8000.00", Money(impact, "supplier", "availableBefore"));
        Assert.Equal("0.00", Money(impact, "supplier", "availableAfter")); // ADR-028: nunca negativo
        Assert.Equal("2000.00", Money(impact, "supplier", "shortfall"));
        Assert.Equal("0.00", Money(impact, "payer", "shortfall"));
        Assert.Equal("2000.00", impact.GetProperty("shortfall").GetString());
        Assert.Equal("40000.00", Money(impact, "payer", "availableAfter"));
        Assert.False(impact.GetProperty("sufficient").GetBoolean());
    }

    [Fact]
    public async Task Get_RecomputesImpactFromTheDatabase_AndConfirmingTheSecondQuoteIsInsufficientCredit()
    {
        var one = await _app.ClientAsync("proveedor1@demo.test");
        var two = await _app.ClientAsync("proveedor2@demo.test");
        var first = await SimulateAsync(one, "INV-001");
        Assert.Equal(HttpStatusCode.OK, (await ConfirmAsync(one, first.GetProperty("id").GetString()!)).StatusCode); // reservado 10.000,00 de 50.000,00

        var a = await SimulateAsync(one, "INV-012"); // 30.000,00
        var b = await SimulateAsync(two, "INV-011"); // 30.000,00
        foreach (var q in new[] { a, b })
        {
            Assert.Equal("40000.00", Money(q.GetProperty("creditImpact"), "payer", "availableBefore"));
            Assert.Equal("10000.00", Money(q.GetProperty("creditImpact"), "payer", "availableAfter"));
        }

        var confirmA = await ConfirmAsync(one, a.GetProperty("id").GetString()!);
        var bId = b.GetProperty("id").GetString()!;
        var read = (await (await two.GetAsync($"/api/v1/negotiations/{bId}")).ReadJsonAsync()).GetProperty("creditImpact");
        var confirmB = await ConfirmAsync(two, bId);

        Assert.Equal(HttpStatusCode.OK, confirmA.StatusCode);
        Assert.Equal("10000.00", Money(read, "payer", "availableBefore")); // el GET lee la base ahora, no la cotizacion vieja
        Assert.Equal("0.00", Money(read, "payer", "availableAfter")); // ADR-028
        Assert.Equal("20000.00", Money(read, "payer", "shortfall"));
        Assert.Equal("20000.00", read.GetProperty("shortfall").GetString());
        Assert.False(read.GetProperty("sufficient").GetBoolean());
        Assert.Equal(HttpStatusCode.Conflict, confirmB.StatusCode);
        Assert.Equal("INSUFFICIENT_CREDIT", (await confirmB.ReadRawAsync()).GetProperty("code").GetString());
        var credit = await (await one.GetAsync("/api/v1/credit")).ReadJsonAsync();
        Assert.Equal("10000.00", credit.GetProperty("payerAvailable").GetString()); // nunca negativo
    }

    [Fact]
    public async Task AfterConfirming_CreditImpactIsNull_InConfirmAndInGet()
    {
        var client = await _app.ClientAsync("proveedor1@demo.test");
        var id = (await SimulateAsync(client, "INV-001")).GetProperty("id").GetString()!;

        var confirmed = await (await ConfirmAsync(client, id)).ReadJsonAsync();
        var detail = await (await client.GetAsync($"/api/v1/negotiations/{id}")).ReadJsonAsync();

        Assert.Equal(JsonValueKind.Null, confirmed.GetProperty("creditImpact").ValueKind);
        Assert.Equal(JsonValueKind.Null, detail.GetProperty("creditImpact").ValueKind);
    }

    [Fact]
    public async Task Simulate_SameKeyAndBody_ReplaysTheSameImpact()
    {
        var client = await _app.ClientAsync("proveedor1@demo.test");
        var key = Key();
        async Task<string> Send()
        {
            var r = new HttpRequestMessage(HttpMethod.Post, "/api/v1/negotiations/simulate") { Content = JsonContent.Create(new { invoiceIds = new[] { "INV-001" } }) };
            r.Headers.Add("Idempotency-Key", key);
            return await (await client.SendAsync(r)).Content.ReadAsStringAsync();
        }

        Assert.Equal(await Send(), await Send());
    }
}