using System.Globalization;
using System.Net;
using System.Text.Json;

namespace ProntoPago.AcceptanceTests;

/// <summary>
/// ADR-022 y ADR-023: el filtro eligible de GET /invoices se calcula en SQL y debe coincidir con la regla RN-08 escrita aparte aqui
/// (AVAILABLE, plazo 10..120, valor 100,00 o mas), en bordes de plazo y de monto, y con RESERVED.
/// </summary>
public sealed class InvoiceListScenarioTests : IDisposable
{
    private readonly AcceptanceApp _app = new(devHooks: true);

    public void Dispose() => _app.Dispose();

    private static bool Rn08(JsonElement i) =>
        i.GetProperty("status").GetString() == "AVAILABLE"
        && i.GetProperty("termDays").GetInt32() is >= 10 and <= 120
        && decimal.Parse(i.GetProperty("amount").GetString()!, CultureInfo.InvariantCulture) >= 100.00m;

    private static string[] Ids(Resp r) => r.Json.EnumerateArray().Select(e => e.GetProperty("id").GetString()!).ToArray();

    [Fact]
    public async Task EligibleFilter_MatchesRn08_AtTermAndAmountBordersAndWithReservedInvoices()
    {
        // Bordes de monto (99,99 / 100,00) y un estado RESERVED (IN_ACTIVE_NEGOTIATION).
        _app.Scalar("UPDATE invoices SET amount_cents = 9999 WHERE id = 'INV-009'");
        _app.Scalar("UPDATE invoices SET amount_cents = 10000 WHERE id = 'INV-008'");
        _app.Scalar("UPDATE invoices SET status = 'RESERVED' WHERE id = 'INV-012'");
        var termsSeen = new HashSet<int>();

        // Cada dia habil de marzo a junio mueve el plazo de las 11 facturas y cruza los bordes 10 y 120.
        for (var day = new DateOnly(2026, 3, 2); day <= new DateOnly(2026, 6, 30); day = day.AddDays(1))
        {
            if (day.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday)
            {
                continue;
            }

            // Los tokens vencen con el reloj fijo: se ingresa de nuevo antes y despues de mover el reloj.
            var op = await _app.LoginAsync(AcceptanceApp.Operator);
            var clock = await AcceptanceApp.SetClock(op, $"{day:yyyy-MM-dd}T10:00:00-05:00");
            Assert.Equal(HttpStatusCode.OK, clock.Status);
            var s1 = await _app.LoginAsync(AcceptanceApp.Supplier1);
            var all = await s1.Get("/api/v1/invoices?pageSize=100");
            var yes = await s1.Get("/api/v1/invoices?eligible=true&pageSize=100");
            var no = await s1.Get("/api/v1/invoices?eligible=false&pageSize=100");

            Assert.True(all.Status == HttpStatusCode.OK, all.Raw);
            var items = all.Json.EnumerateArray().ToList();
            items.ForEach(i => termsSeen.Add(i.GetProperty("termDays").GetInt32()));
            var expectedYes = items.Where(Rn08).Select(i => i.GetProperty("id").GetString()!).Order().ToArray();
            var expectedNo = items.Where(i => !Rn08(i)).Select(i => i.GetProperty("id").GetString()!).Order().ToArray();
            Assert.True(expectedYes.SequenceEqual(Ids(yes).Order()), $"{day}: filtro eligible=true {string.Join(",", Ids(yes))} vs regla {string.Join(",", expectedYes)}");
            Assert.True(expectedNo.SequenceEqual(Ids(no).Order()), $"{day}: filtro eligible=false difiere de la regla");
            // La bandera de cada fila tambien coincide con la regla y los motivos estan vacios solo si es elegible.
            Assert.All(items, i =>
            {
                Assert.Equal(Rn08(i), i.GetProperty("eligible").GetBoolean());
                Assert.Equal(Rn08(i), i.GetProperty("ineligibleReasons").GetArrayLength() == 0);
            });
            Assert.Equal(expectedYes.Length, yes.Meta.GetProperty("totalItems").GetInt32());
            Assert.Equal(expectedNo.Length, no.Meta.GetProperty("totalItems").GetInt32());
        }

        // La prueba solo vale si realmente toco los bordes.
        Assert.Contains(10, termsSeen);
        Assert.Contains(9, termsSeen);
        Assert.Contains(120, termsSeen);
        Assert.Contains(121, termsSeen);
        Assert.Contains(termsSeen, t => t < 0);
    }

    [Fact]
    public async Task ReservedInvoice_IsReportedAsInActiveNegotiationAndNotEligible()
    {
        var s1 = await _app.LoginAsync(AcceptanceApp.Supplier1);
        var negotiation = await AcceptanceApp.Simulate(s1, "INV-001");
        var confirm = await AcceptanceApp.Confirm(s1, negotiation);
        Assert.Equal(HttpStatusCode.OK, confirm.Status);

        var r = await s1.Get("/api/v1/invoices?status=RESERVED");
        var no = await s1.Get("/api/v1/invoices?eligible=false&status=RESERVED");

        Assert.Equal(["INV-001"], Ids(r));
        var reasons = r.Json[0].GetProperty("ineligibleReasons").EnumerateArray().Select(e => e.GetProperty("code").GetString()!).ToArray();
        Assert.Equal(["IN_ACTIVE_NEGOTIATION"], reasons);
        Assert.Equal(["INV-001"], Ids(no));
        Assert.DoesNotContain("INV-001", Ids(await s1.Get("/api/v1/invoices?eligible=true&pageSize=100")));
    }

    [Fact]
    public async Task PastDue_OnFridayTheThirteenth_IsReportedAsPastDueNotAsShortTerm()
    {
        var op = await _app.LoginAsync(AcceptanceApp.Operator);
        await AcceptanceApp.SetClock(op, "2026-03-13T10:00:00-05:00");
        var s1 = await _app.LoginAsync(AcceptanceApp.Supplier1);

        var all = await s1.Get("/api/v1/invoices?pageSize=100");

        var late = all.Json.EnumerateArray().Where(i => i.GetProperty("termDays").GetInt32() < 0).ToList();
        Assert.NotEmpty(late);
        foreach (var i in late)
        {
            Assert.False(i.GetProperty("eligible").GetBoolean());
            var codes = i.GetProperty("ineligibleReasons").EnumerateArray().Select(e => e.GetProperty("code").GetString()).ToArray();
            Assert.Contains("INVOICE_PAST_DUE", codes);
            Assert.DoesNotContain("TERM_TOO_SHORT", codes);
        }

        // Simular una vencida: se rechaza todo con el mismo motivo por factura (RN-09).
        var sim = await s1.Post("/api/v1/negotiations/simulate", new { invoiceIds = new[] { late[0].GetProperty("id").GetString() } });
        Assert.Equal(HttpStatusCode.UnprocessableEntity, sim.Status);
        Assert.Contains("INVOICE_PAST_DUE", sim.Raw);
    }

    [Fact]
    public async Task Paging_ReturnsStableOrderedPagesWithoutLossOrRepeats()
    {
        var s1 = await _app.LoginAsync(AcceptanceApp.Supplier1);
        var seen = new List<string>();

        for (var page = 1; page <= 4; page++)
        {
            var r = await s1.Get($"/api/v1/invoices?pageSize=3&page={page}");
            Assert.Equal(11, r.Meta.GetProperty("totalItems").GetInt32());
            Assert.Equal(4, r.Meta.GetProperty("totalPages").GetInt32());
            seen.AddRange(Ids(r));
        }

        Assert.Equal(11, seen.Count);
        Assert.Equal(11, seen.Distinct().Count());
        Assert.Equal((await s1.Get("/api/v1/invoices?pageSize=100")).Json.EnumerateArray().Select(e => e.GetProperty("id").GetString()), seen);
        Assert.Equal(HttpStatusCode.BadRequest, (await s1.Get("/api/v1/invoices?pageSize=101")).Status);
        Assert.Equal(HttpStatusCode.BadRequest, (await s1.Get("/api/v1/invoices?eligible=maybe")).Status);
    }
}