using System.Net;

namespace ProntoPago.IntegrationTests;

/// <summary>
/// be-3-review M-02 y M-03 (ADR-019): dos instancias de la API contra la misma base PostgreSQL. ES-03 y ES-05 con conexiones y procesos
/// de aplicación distintos, y comprobación exacta de que no queda cupo útil sin usar.
/// </summary>
public sealed class MultiInstanceTests : DisbursementHarness
{
    private TestApp StartShared(TestApp other) => Track(new TestApp(extra: new() { ["Worker:Enabled"] = "false" }, shareDatabaseWith: other));

    private static async Task<string> SimulateAsync(HttpClient client, string invoice) =>
        (await Json(await Send(client, HttpMethod.Post, "/api/v1/negotiations/simulate", new { invoiceIds = new[] { invoice } })))
            .GetProperty("id").GetString()!;

    [Fact]
    public async Task Es05_TwoInstances_TwoSuppliersCompeteForLastCredit_ExactlyOneWins()
    {
        for (var round = 0; round < 5; round++)
        {
            var first = Start(worker: false);
            var second = StartShared(first);
            var one = await first.ClientAsync("proveedor1@demo.test");
            var two = await second.ClientAsync("proveedor2@demo.test");
            var a = await SimulateAsync(one, "INV-012"); // 30.000,00
            var b = await SimulateAsync(two, "INV-011"); // 30.000,00 sobre un cupo de 50.000,00

            var responses = await Task.WhenAll(
                Send(one, HttpMethod.Post, $"/api/v1/negotiations/{a}/confirm"), Send(two, HttpMethod.Post, $"/api/v1/negotiations/{b}/confirm"));

            Assert.Equal(1, responses.Count(r => r.StatusCode == HttpStatusCode.OK));
            Assert.Equal(1, responses.Count(r => r.StatusCode == HttpStatusCode.Conflict));
            Assert.Equal(3000000, Scalar(first, "SELECT reserved_cents FROM payers"));
            Assert.Equal(1, Scalar(first, "SELECT COUNT(*) FROM outbox"));
        }
    }

    [Fact]
    public async Task Es03_TwoInstances_ManyQuotes_ReservedIsSumOfConfirmedAndNoUsefulCreditIsLeftUnused()
    {
        var first = Start(worker: false);
        var second = StartShared(first);
        var one = await first.ClientAsync("proveedor1@demo.test");
        var oneOnSecond = await second.ClientAsync("proveedor1@demo.test");
        var two = await second.ClientAsync("proveedor2@demo.test");
        var quotes = new List<(HttpClient Client, string Id)>();
        var onFirst = true;
        foreach (var inv in new[] { "INV-012", "INV-001", "INV-009", "INV-008", "INV-002", "INV-003", "INV-004" })
        {
            quotes.Add((onFirst ? one : oneOnSecond, await SimulateAsync(one, inv)));
            onFirst = !onFirst;
        }

        quotes.Add((two, await SimulateAsync(two, "INV-011")));
        quotes.Add((two, await SimulateAsync(two, "INV-010")));

        var responses = await Task.WhenAll(quotes.Select(q => Send(q.Client, HttpMethod.Post, $"/api/v1/negotiations/{q.Id}/confirm")));

        foreach (var r in responses.Where(r => r.StatusCode != HttpStatusCode.OK))
        {
            Assert.Equal(HttpStatusCode.Conflict, r.StatusCode);
            Assert.Equal("INSUFFICIENT_CREDIT", (await Json(r)).GetProperty("code").GetString());
        }

        var ok = responses.Count(r => r.StatusCode == HttpStatusCode.OK);
        var reserved = Scalar(first, "SELECT reserved_cents FROM payers");
        Assert.Equal(reserved, Scalar(first, "SELECT SUM(amount_cents) FROM invoices WHERE status = 'RESERVED'"));
        Assert.Equal(reserved, Scalar(first, "SELECT SUM(reserved_cents) FROM suppliers"));
        Assert.Equal(ok, Scalar(first, "SELECT COUNT(*) FROM negotiations WHERE status = 'CONFIRMED'"));
        Assert.True(reserved is >= 0 and <= 5000000, $"reservado {reserved}");

        // M-03: ninguna cotización rechazada habría cabido en el cupo que quedó libre.
        if (ok < quotes.Count)
        {
            var smallestRejected = Scalar(first, "SELECT MIN(total_amount_cents) FROM negotiations WHERE status = 'QUOTED'");
            Assert.True(reserved + smallestRejected > 5000000, $"cupo libre {5000000 - reserved} alcanzaba para {smallestRejected}");
        }
    }
}
