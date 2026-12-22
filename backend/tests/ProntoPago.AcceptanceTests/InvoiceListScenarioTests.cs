using System.Globalization;
using System.Net;
using System.Text.Json;

namespace ProntoPago.AcceptanceTests;

/// <summary>
/// ADR-022, ADR-023 y ADR-024: el filtro status (estado visible) de GET /invoices se calcula en SQL y debe coincidir con la regla
/// RN-08 y la precedencia del contrato escritas aparte aqui, en bordes de plazo y de monto, y con RESERVED y NEGOTIATED.
/// </summary>
public sealed class InvoiceListScenarioTests : IDisposable
{
    private readonly AcceptanceApp _app = new(devHooks: true);

    public void Dispose() => _app.Dispose();

    /// <summary>RN-08 escrita aparte de la implementacion: AVAILABLE, plazo 10..120, valor 100,00 o mas.</summary>
    private static bool Rn08(JsonElement i) =>
        i.GetProperty("status").GetString() == "AVAILABLE"
        && i.GetProperty("termDays").GetInt32() is >= 10 and <= 120
        && decimal.Parse(i.GetProperty("amount").GetString()!, CultureInfo.InvariantCulture) >= 100.00m;

    /// <summary>
    /// Estado visible esperado (ADR-024), calculado aqui desde los datos crudos de la fila y con la precedencia del contrato:
    /// NEGOTIATED, RESERVED, BLOCKED, PAST_DUE (plazo negativo), ELIGIBLE, NOT_ELIGIBLE.
    /// </summary>
    private static string ExpectedDisplay(JsonElement i)
    {
        var status = i.GetProperty("status").GetString()!;
        if (status != "AVAILABLE")
        {
            return status;
        }

        if (i.GetProperty("termDays").GetInt32() < 0)
        {
            return "PAST_DUE";
        }

        return Rn08(i) ? "ELIGIBLE" : "NOT_ELIGIBLE";
    }

    private static readonly string[] AllDisplay = ["NEGOTIATED", "RESERVED", "BLOCKED", "PAST_DUE", "ELIGIBLE", "NOT_ELIGIBLE"];

    private static string[] Ids(Resp r) => r.Json.EnumerateArray().Select(e => e.GetProperty("id").GetString()!).ToArray();

    [Fact]
    public async Task DisplayStatusFilter_MatchesRn08AndPrecedence_AtTermAndAmountBordersAndWithReservedInvoices()
    {
        // Bordes de monto (99,99 / 100,00) y un RESERVED. La semilla ya trae un NEGOTIATED (INV-007) y un BLOCKED (INV-013).
        _app.Scalar("UPDATE invoices SET amount_cents = 9999 WHERE id = 'INV-009'");
        _app.Scalar("UPDATE invoices SET amount_cents = 10000 WHERE id = 'INV-008'");
        _app.Scalar("UPDATE invoices SET status = 'RESERVED' WHERE id = 'INV-012'");
        var termsSeen = new HashSet<int>();
        var displaySeen = new HashSet<string>();

        // Cada dia habil de marzo a junio mueve el plazo de las facturas y cruza los bordes 10 y 120 y el vencimiento.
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

            Assert.True(all.Status == HttpStatusCode.OK, all.Raw);
            var items = all.Json.EnumerateArray().ToList();
            items.ForEach(i => termsSeen.Add(i.GetProperty("termDays").GetInt32()));

            // Cada fila trae el estado visible que dicta la regla, y la bandera eligible sigue siendo RN-08.
            Assert.All(items, i =>
            {
                var expected = ExpectedDisplay(i);
                displaySeen.Add(expected);
                Assert.True(expected == i.GetProperty("displayStatus").GetString(),
                    $"{day} {i.GetProperty("id")}: displayStatus {i.GetProperty("displayStatus")} vs regla {expected}");
                Assert.Equal(Rn08(i), i.GetProperty("eligible").GetBoolean());
                Assert.Equal(Rn08(i), i.GetProperty("ineligibleReasons").GetArrayLength() == 0);
            });

            // El filtro en la base devuelve exactamente las filas de ese estado, y los seis conjuntos son disjuntos y suman todo.
            var union = new List<string>();
            foreach (var display in AllDisplay)
            {
                var r = await s1.Get($"/api/v1/invoices?status={display}&pageSize=100");
                Assert.True(r.Status == HttpStatusCode.OK, r.Raw);
                var expectedIds = items.Where(i => ExpectedDisplay(i) == display).Select(i => i.GetProperty("id").GetString()!).Order().ToArray();
                Assert.True(expectedIds.SequenceEqual(Ids(r).Order()), $"{day}: status={display} devolvio {string.Join(",", Ids(r))} vs regla {string.Join(",", expectedIds)}");
                Assert.Equal(expectedIds.Length, r.Meta.GetProperty("totalItems").GetInt32());
                union.AddRange(Ids(r));
            }

            Assert.Equal(items.Count, union.Count);
            Assert.Equal(items.Count, union.Distinct().Count());
        }

        // La prueba solo vale si realmente toco los bordes y vio todos los estados.
        Assert.Contains(10, termsSeen);
        Assert.Contains(9, termsSeen);
        Assert.Contains(120, termsSeen);
        Assert.Contains(121, termsSeen);
        Assert.Contains(termsSeen, t => t < 0);
        Assert.Superset(new HashSet<string>(["NEGOTIATED", "RESERVED", "BLOCKED", "PAST_DUE", "ELIGIBLE", "NOT_ELIGIBLE"]), displaySeen);
    }

    [Fact]
    public async Task ReservedInvoice_IsReportedAsReservedWithInActiveNegotiationReasonAndNotEligible()
    {
        var s1 = await _app.LoginAsync(AcceptanceApp.Supplier1);
        var negotiation = await AcceptanceApp.Simulate(s1, "INV-001");
        var confirm = await AcceptanceApp.Confirm(s1, negotiation);
        Assert.Equal(HttpStatusCode.OK, confirm.Status);

        var reserved = await s1.Get("/api/v1/invoices?status=RESERVED");

        Assert.Equal(["INV-001"], Ids(reserved));
        Assert.Equal("RESERVED", reserved.Json[0].GetProperty("displayStatus").GetString());
        Assert.False(reserved.Json[0].GetProperty("eligible").GetBoolean());
        var reasons = reserved.Json[0].GetProperty("ineligibleReasons").EnumerateArray().Select(e => e.GetProperty("code").GetString()!).ToArray();
        Assert.Equal(["IN_ACTIVE_NEGOTIATION"], reasons);
        // Una reservada no aparece en ningun otro filtro (un solo estado visible por factura).
        foreach (var other in AllDisplay.Where(d => d != "RESERVED"))
        {
            Assert.DoesNotContain("INV-001", Ids(await s1.Get($"/api/v1/invoices?status={other}&pageSize=100")));
        }
    }

    [Fact]
    public async Task RemovedEligibleParameterAndUnknownStatus_AreRejectedWithoutBeingMorePermissive()
    {
        var s1 = await _app.LoginAsync(AcceptanceApp.Supplier1);

        foreach (var query in new[] { "eligible=true", "eligible=false", "eligible=maybe", "status=AVAILABLE", "status=eligible", "status=PAST" })
        {
            var r = await s1.Get($"/api/v1/invoices?{query}");
            Assert.True(r.Status == HttpStatusCode.BadRequest, $"{query}: {(int)r.Status} {r.Raw}");
            Assert.Equal("VALIDATION_ERROR", r.Code);
        }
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
        Assert.Equal(HttpStatusCode.BadRequest, (await s1.Get("/api/v1/invoices?status=BOGUS")).Status);
    }
}