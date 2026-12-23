using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using ProntoPago.Domain.Invoices;
using ProntoPago.Infrastructure.Persistence;
using ProntoPago.Infrastructure.Persistence.Entities;

namespace ProntoPago.IntegrationTests;

/// <summary>ADR-024: displayStatus. El filtro de la base y la funcion de dominio deben dar el mismo conjunto.</summary>
public sealed class InvoiceDisplayStatusTests
{
    private static readonly string[] AllValues = ["NEGOTIATED", "RESERVED", "BLOCKED", "PAST_DUE", "ELIGIBLE", "NOT_ELIGIBLE"];

    private static async Task<JsonElement> Get(HttpClient client, string query) =>
        await (await client.GetAsync("/api/v1/invoices" + query)).ReadRawAsync();

    private static List<(string Id, string Display)> Items(JsonElement body) => body.GetProperty("data").EnumerateArray()
        .Select(i => (i.GetProperty("id").GetString()!, i.GetProperty("displayStatus").GetString()!)).ToList();

    [Fact]
    public async Task NegotiatedInvoice_PastItsDueDate_IsNegotiatedAndNeverPastDue()
    {
        // Lunes 2026-06-01: INV-007 (NEGOTIATED) vencio el 2026-05-15.
        using var app = new TestApp(extra: new() { ["Clock:Instant"] = "2026-06-01T10:00:00-05:00" });
        var client = await app.ClientAsync("proveedor1@demo.test");

        var all = Items(await Get(client, "?pageSize=100"));
        var pastDue = Items(await Get(client, "?status=PAST_DUE"));
        var negotiated = Items(await Get(client, "?status=NEGOTIATED"));

        Assert.Contains(("INV-007", "NEGOTIATED"), all);
        Assert.DoesNotContain(pastDue, i => i.Id == "INV-007");
        Assert.Contains(negotiated, i => i.Id == "INV-007");
        Assert.All(negotiated, i => Assert.Equal("NEGOTIATED", i.Display));
        Assert.All(pastDue, i => Assert.Equal("PAST_DUE", i.Display));
    }

    [Fact]
    public async Task Reserved_AppearsAsReservedAndNotAsNotEligible()
    {
        using var app = new TestApp();
        await Seed(app, new InvoiceEntity { Id = "SYN-R", SupplierId = "S-001", Amount = 500m, DueDate = new DateOnly(2026, 4, 20), Status = "RESERVED" });
        var client = await app.ClientAsync("proveedor1@demo.test");

        Assert.Equal([("SYN-R", "RESERVED")], Items(await Get(client, "?status=RESERVED")));
        Assert.DoesNotContain(Items(await Get(client, "?status=NOT_ELIGIBLE")), i => i.Id == "SYN-R");
    }

    [Theory]
    [InlineData("2026-03-02T10:00:00-05:00")] // lunes: la semilla
    [InlineData("2026-03-13T10:00:00-05:00")] // vencen INV-004 e INV-005
    [InlineData("2026-05-20T10:00:00-05:00")] // INV-007 negociada y vencida
    [InlineData("2026-06-01T10:00:00-05:00")]
    public async Task DatabaseFilter_MatchesDomainFunction_ForEveryValueAndPaging(string instant)
    {
        using var app = new TestApp(extra: new() { ["Clock:Instant"] = instant });
        await Seed(app, Synthetic());
        var client = await app.ClientAsync("proveedor1@demo.test");

        var full = await Get(client, "?pageSize=100");
        var valueDate = DateOnly.Parse(full.GetProperty("meta").GetProperty("valueDate").GetString()!);
        List<InvoiceEntity> rows;
        using (var scope = app.Services.CreateScope())
        {
            rows = await scope.ServiceProvider.GetRequiredService<AppDbContext>().Invoices.AsNoTracking().Where(i => i.SupplierId == "S-001").ToListAsync();
        }

        var expected = rows.OrderBy(i => i.DueDate).ThenBy(i => i.Id, StringComparer.Ordinal)
            .Select(i => (i.Id, Display: InvoiceDisplay.Compute(i.Status, i.DueDate, valueDate, i.Amount))).ToList();
        Assert.Equal(expected, Items(full)); // la insignia sale de la funcion de dominio

        var seen = 0;
        foreach (var value in AllValues)
        {
            var want = expected.Where(e => e.Display == value).Select(e => e.Id).ToList();
            var one = await Get(client, $"?status={value}&pageSize=100");
            Assert.Equal(want, Items(one).Select(i => i.Id));
            Assert.Equal(want.Count, one.GetProperty("meta").GetProperty("totalItems").GetInt32());

            // Paginacion: las paginas de 3 se concatenan en el mismo orden y totalPages sale del mismo predicado.
            var pages = (want.Count + 2) / 3;
            var joined = new List<string>();
            for (var page = 1; page <= Math.Max(pages, 1); page++)
            {
                var body = await Get(client, $"?status={value}&pageSize=3&page={page}");
                joined.AddRange(Items(body).Select(i => i.Id));
                Assert.Equal(want.Count, body.GetProperty("meta").GetProperty("totalItems").GetInt32());
                Assert.Equal(pages, body.GetProperty("meta").GetProperty("totalPages").GetInt32());
            }

            Assert.Equal(want, joined);
            seen += want.Count;
        }

        Assert.Equal(expected.Count, seen); // cada factura tiene un solo estado: los filtros no se solapan
    }

    // Fecha valor 2026-03-02: bordes del plazo (0, 9, 10, 120, 121), del valor (99,99 y 100,00), vencida y los tres estados de dominio.
    private static InvoiceEntity[] Synthetic() =>
    [
        Inv("SYN-A", 500m, "2026-03-02"),
        Inv("SYN-B", 500m, "2026-03-11"),
        Inv("SYN-C", 100.00m, "2026-03-12"),
        Inv("SYN-D", 99.99m, "2026-03-12"),
        Inv("SYN-E", 500m, "2026-06-30"),
        Inv("SYN-F", 500m, "2026-07-01"),
        Inv("SYN-G", 500m, "2026-03-01"),
        Inv("SYN-H", 500m, "2026-02-01", "RESERVED"),
        Inv("SYN-I", 500m, "2026-02-01", "NEGOTIATED"),
        Inv("SYN-J", 500m, "2026-02-01", "BLOCKED"),
        Inv("SYN-K", 500m, "2026-04-20", "RESERVED"),
    ];

    private static InvoiceEntity Inv(string id, decimal amount, string due, string status = "AVAILABLE") =>
        new() { Id = id, SupplierId = "S-001", Amount = amount, DueDate = DateOnly.Parse(due), Status = status };

    private static async Task Seed(TestApp app, params InvoiceEntity[] invoices)
    {
        using var scope = app.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        db.Invoices.AddRange(invoices);
        await db.SaveChangesAsync();
    }
}