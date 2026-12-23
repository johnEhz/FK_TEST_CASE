using System.Net;
using System.Text.Json;

namespace ProntoPago.IntegrationTests;

/// <summary>ADR-022 y ADR-024: GET /invoices con status (estado visible), page y pageSize. Semilla S-001: 11 facturas, 7 elegibles; valor 2026-03-02.</summary>
public sealed class InvoiceListTests : IDisposable
{
    // Orden por vencimiento y luego id (S-001).
    private static readonly string[] AllOrdered =
        ["INV-005", "INV-004", "INV-002", "INV-003", "INV-013", "INV-012", "INV-001", "INV-007", "INV-008", "INV-009", "INV-006"];

    private readonly TestApp _app = new();

    public void Dispose() => _app.Dispose();

    private static async Task<(HttpStatusCode Status, JsonElement Body)> Get(HttpClient client, string query)
    {
        var response = await client.GetAsync("/api/v1/invoices" + query);
        return (response.StatusCode, await response.ReadRawAsync());
    }

    private static string[] Ids(JsonElement body) => body.GetProperty("data").EnumerateArray().Select(i => i.GetProperty("id").GetString()!).ToArray();

    private static int Meta(JsonElement body, string name) => body.GetProperty("meta").GetProperty(name).GetInt32();

    [Fact]
    public async Task List_NoParameters_ReturnsFirstPageOrderedByDueDateThenId()
    {
        var (status, body) = await Get(await _app.ClientAsync("proveedor1@demo.test"), "");

        Assert.Equal(HttpStatusCode.OK, status);
        Assert.Equal(AllOrdered, Ids(body));
        Assert.Equal((1, 20, 11, 1), (Meta(body, "page"), Meta(body, "pageSize"), Meta(body, "totalItems"), Meta(body, "totalPages")));
        Assert.Equal("2026-03-02", body.GetProperty("meta").GetProperty("valueDate").GetString());
        Assert.False(string.IsNullOrEmpty(body.GetProperty("meta").GetProperty("correlationId").GetString()));
    }

    [Theory]
    [InlineData("status=ELIGIBLE", 7)]
    [InlineData("status=NOT_ELIGIBLE", 2)] // INV-005 (plazo 4) e INV-006 (plazo 212)
    [InlineData("status=NEGOTIATED", 1)]
    [InlineData("status=BLOCKED", 1)]
    [InlineData("status=RESERVED", 0)]
    [InlineData("status=PAST_DUE", 0)]
    public async Task List_Filters_CountOnlyMatchingRows(string query, int expected)
    {
        var (status, body) = await Get(await _app.ClientAsync("proveedor1@demo.test"), "?" + query);

        Assert.Equal(HttpStatusCode.OK, status);
        Assert.Equal(expected, Meta(body, "totalItems"));
        Assert.Equal(expected, Ids(body).Length);
        Assert.Equal(expected == 0 ? 0 : 1, Meta(body, "totalPages"));
    }

    [Fact]
    public async Task List_EligibleFilter_AgreesWithEligibleFlagAndDisplayStatusOfEachItem()
    {
        var client = await _app.ClientAsync("proveedor1@demo.test");

        var (_, yes) = await Get(client, "?status=ELIGIBLE");
        var (_, no) = await Get(client, "?status=NOT_ELIGIBLE&pageSize=100");
        var (_, rest) = await Get(client, "?status=NEGOTIATED");

        Assert.All(yes.GetProperty("data").EnumerateArray(), i =>
        {
            Assert.True(i.GetProperty("eligible").GetBoolean());
            Assert.Equal("ELIGIBLE", i.GetProperty("displayStatus").GetString());
        });
        Assert.All(no.GetProperty("data").EnumerateArray(), i => Assert.False(i.GetProperty("eligible").GetBoolean()));
        Assert.Equal(["INV-004", "INV-002", "INV-003", "INV-012", "INV-001", "INV-008", "INV-009"], Ids(yes));
        Assert.Equal(["INV-005", "INV-006"], Ids(no));
        Assert.Equal(["INV-007"], Ids(rest));
    }

    [Fact]
    public async Task List_Pagination_SplitsInOrderAndTotalsAreStable()
    {
        var client = await _app.ClientAsync("proveedor1@demo.test");

        var (_, p1) = await Get(client, "?pageSize=5&page=1");
        var (_, p2) = await Get(client, "?pageSize=5&page=2");
        var (_, p3) = await Get(client, "?pageSize=5&page=3");

        Assert.Equal(AllOrdered.Take(5), Ids(p1));
        Assert.Equal(AllOrdered.Skip(5).Take(5), Ids(p2));
        Assert.Equal(AllOrdered.Skip(10), Ids(p3));
        foreach (var (page, body) in new[] { (1, p1), (2, p2), (3, p3) })
        {
            Assert.Equal((page, 5, 11, 3), (Meta(body, "page"), Meta(body, "pageSize"), Meta(body, "totalItems"), Meta(body, "totalPages")));
            Assert.Equal("2026-03-02", body.GetProperty("meta").GetProperty("valueDate").GetString());
        }
    }

    [Fact]
    public async Task List_FilterIsAppliedBeforePaging()
    {
        var (_, body) = await Get(await _app.ClientAsync("proveedor1@demo.test"), "?status=ELIGIBLE&pageSize=3&page=2");

        Assert.Equal(["INV-012", "INV-001", "INV-008"], Ids(body));
        Assert.Equal((2, 3, 7, 3), (Meta(body, "page"), Meta(body, "pageSize"), Meta(body, "totalItems"), Meta(body, "totalPages")));
    }

    [Fact]
    public async Task List_PageBeyondLast_Returns200WithEmptyData()
    {
        var (status, body) = await Get(await _app.ClientAsync("proveedor1@demo.test"), "?pageSize=5&page=4");

        Assert.Equal(HttpStatusCode.OK, status);
        Assert.Empty(Ids(body));
        Assert.Equal((4, 5, 11, 3), (Meta(body, "page"), Meta(body, "pageSize"), Meta(body, "totalItems"), Meta(body, "totalPages")));
    }

    [Theory]
    [InlineData("pageSize=0", "pageSize")]
    [InlineData("pageSize=101", "pageSize")]
    [InlineData("page=0", "page")]
    [InlineData("page=-1", "page")]
    [InlineData("page=abc", "page")]
    [InlineData("pageSize=x", "pageSize")]
    [InlineData("status=X", "status")]
    [InlineData("status=available", "status")]
    [InlineData("status=AVAILABLE", "status")] // ya no es un estado visible (ADR-024)
    [InlineData("status=eligible", "status")]
    [InlineData("eligible=true", "eligible")] // retirado (ADR-024)
    [InlineData("eligible=false", "eligible")]
    [InlineData("eligible=si", "eligible")]
    [InlineData("status=PAST_DUE&eligible=true", "eligible")]
    public async Task List_InvalidParameter_Returns400WithFieldName(string query, string field)
    {
        var (status, body) = await Get(await _app.ClientAsync("proveedor1@demo.test"), "?" + query);

        Assert.Equal(HttpStatusCode.BadRequest, status);
        Assert.Equal("VALIDATION_ERROR", body.GetProperty("code").GetString());
        Assert.Contains(body.GetProperty("fields").EnumerateArray(), f => f.GetProperty("field").GetString() == field);
        Assert.False(string.IsNullOrEmpty(body.GetProperty("correlationId").GetString()));
    }

    [Fact]
    public async Task List_PageSizeBounds_AreAccepted()
    {
        var client = await _app.ClientAsync("proveedor1@demo.test");

        Assert.Equal(HttpStatusCode.OK, (await Get(client, "?pageSize=1")).Status);
        Assert.Equal(HttpStatusCode.OK, (await Get(client, "?pageSize=100")).Status);
        Assert.Single(Ids((await Get(client, "?pageSize=1")).Body));
    }

    [Theory]
    [InlineData("")]
    [InlineData("?status=ELIGIBLE")]
    [InlineData("?status=NOT_ELIGIBLE&pageSize=100")]
    public async Task List_AnyFilter_NeverShowsAnotherSuppliersInvoices(string query)
    {
        var (_, other) = await Get(await _app.ClientAsync("proveedor2@demo.test"), query);
        var (_, mine) = await Get(await _app.ClientAsync("proveedor1@demo.test"), query);

        Assert.All(Ids(other), id => Assert.Contains(id, new[] { "INV-010", "INV-011" }));
        Assert.DoesNotContain(Ids(mine), id => id is "INV-010" or "INV-011");
    }

    [Fact]
    public async Task List_SupplierIdParameter_IsIgnoredAndOperatorIsRejected()
    {
        var (_, body) = await Get(await _app.ClientAsync("proveedor2@demo.test"), "?supplierId=S-001");
        var asOperator = await _app.ClientAsync("mixto@demo.test", "OPERATOR");

        Assert.Equal(["INV-010", "INV-011"], Ids(body).Order());
        Assert.Equal(HttpStatusCode.Forbidden, (await Get(asOperator, "")).Status);
        Assert.Equal(HttpStatusCode.Unauthorized, (await Get(_app.CreateClient(), "")).Status);
    }

    [Fact]
    public async Task List_PastDueInvoice_IsReportedAsPastDueAndNotEligible()
    {
        // Viernes 2026-03-13: valor 2026-03-13. INV-004 vence 03-12 (ayer) e INV-005 el 03-06.
        using var app = new TestApp(extra: new() { ["Clock:Instant"] = "2026-03-13T10:00:00-05:00" });
        var client = await app.ClientAsync("proveedor1@demo.test");

        var (_, all) = await Get(client, "");
        var (_, eligible) = await Get(client, "?status=ELIGIBLE");
        var (_, pastDue) = await Get(client, "?status=PAST_DUE");
        var items = all.GetProperty("data").EnumerateArray().ToDictionary(i => i.GetProperty("id").GetString()!);

        Assert.Equal("2026-03-13", all.GetProperty("meta").GetProperty("valueDate").GetString());
        foreach (var id in new[] { "INV-004", "INV-005" })
        {
            Assert.False(items[id].GetProperty("eligible").GetBoolean());
            var reason = Assert.Single(items[id].GetProperty("ineligibleReasons").EnumerateArray());
            Assert.Equal("INVOICE_PAST_DUE", reason.GetProperty("code").GetString());
            Assert.Equal("La factura ya venció.", reason.GetProperty("message").GetString());
            Assert.Contains(items[id].GetProperty("termDays").GetInt32(), new[] { -1, -7 });
        }

        Assert.Equal(["INV-005", "INV-004"], Ids(pastDue)); // por vencimiento
        Assert.All(pastDue.GetProperty("data").EnumerateArray(), i => Assert.Equal("PAST_DUE", i.GetProperty("displayStatus").GetString()));
        Assert.DoesNotContain("INV-004", Ids(eligible));
        Assert.DoesNotContain("INV-005", Ids(eligible));
        Assert.Equal(["INV-002", "INV-003", "INV-012", "INV-001", "INV-008", "INV-009"], Ids(eligible));
    }
}