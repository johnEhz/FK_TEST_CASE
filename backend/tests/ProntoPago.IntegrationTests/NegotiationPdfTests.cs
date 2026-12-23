using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;

namespace ProntoPago.IntegrationTests;

public sealed class NegotiationPdfTests : IDisposable
{
    private readonly TestApp _app = new();

    public void Dispose() => _app.Dispose();

    private static string Key() => "key-" + Guid.NewGuid().ToString("N");

    private static async Task<string> SimulateAsync(HttpClient client, params string[] ids)
    {
        var r = new HttpRequestMessage(HttpMethod.Post, "/api/v1/negotiations/simulate") { Content = JsonContent.Create(new { invoiceIds = ids }) };
        r.Headers.Add("Idempotency-Key", Key());
        var response = await client.SendAsync(r);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.ReadJsonAsync()).GetProperty("id").GetString()!;
    }

    private static async Task ConfirmAsync(HttpClient client, string id)
    {
        var r = new HttpRequestMessage(HttpMethod.Post, $"/api/v1/negotiations/{id}/confirm");
        r.Headers.Add("Idempotency-Key", Key());
        Assert.Equal(HttpStatusCode.OK, (await client.SendAsync(r)).StatusCode);
    }

    private static void AssertPdf(HttpResponseMessage response, string expectedFileName)
    {
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("application/pdf", response.Content.Headers.ContentType!.MediaType);
        Assert.Equal($"attachment; filename=\"{expectedFileName}\"", response.Content.Headers.ContentDisposition is null
            ? string.Join("", response.Headers.GetValues("Content-Disposition")) : response.Content.Headers.ContentDisposition.ToString());
        Assert.Equal("no-store", response.Headers.CacheControl!.ToString());
        Assert.Equal("nosniff", response.Headers.GetValues("X-Content-Type-Options").Single());
        Assert.True(response.Headers.Contains("X-Correlation-Id"));
    }

    private static string Short(string id) => "#" + id.Replace("-", "")[..8].ToUpperInvariant();

    [Fact]
    public async Task One_Owner_GetsPdfWithStoredAmounts()
    {
        var client = await _app.ClientAsync("proveedor1@demo.test");
        var id = await SimulateAsync(client, "INV-001", "INV-002", "INV-004");

        var response = await client.GetAsync($"/api/v1/negotiations/{id}/pdf");

        AssertPdf(response, $"negociacion-{id}.pdf");
        var bytes = await response.Content.ReadAsByteArrayAsync();
        Assert.Equal("%PDF-", Encoding.ASCII.GetString(bytes, 0, 5));
        var text = PdfPlainText.Read(bytes);
        Assert.Contains(id, text);
        foreach (var expected in new[] { "$131.25", "$9,818.75", "$18.75", "$2,469.25", "$197.50", "$12,485.50" })
        {
            Assert.Contains(expected, text);
        }
    }

    [Fact]
    public async Task One_OtherSupplier_Gets404IdenticalToMissing()
    {
        var owner = await _app.ClientAsync("proveedor1@demo.test");
        var id = await SimulateAsync(owner, "INV-001");
        var other = await _app.ClientAsync("proveedor2@demo.test");

        var foreign = await other.GetAsync($"/api/v1/negotiations/{id}/pdf");
        var missing = await other.GetAsync($"/api/v1/negotiations/{Guid.NewGuid()}/pdf");

        Assert.Equal(HttpStatusCode.NotFound, foreign.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);
        var a = await foreign.ReadRawAsync();
        var b = await missing.ReadRawAsync();
        Assert.Equal("NOT_FOUND", a.GetProperty("code").GetString());
        Assert.Equal(b.GetProperty("code").GetString(), a.GetProperty("code").GetString());
        Assert.Equal(b.GetProperty("message").GetString(), a.GetProperty("message").GetString());
    }

    [Fact]
    public async Task NoToken_Gets401Json()
    {
        var anonymous = await _app.ClientAsync();

        foreach (var url in new[] { $"/api/v1/negotiations/{Guid.NewGuid()}/pdf", "/api/v1/negotiations/pdf" })
        {
            var response = await anonymous.GetAsync(url);
            Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
            Assert.Equal("UNAUTHENTICATED", (await response.ReadRawAsync()).GetProperty("code").GetString());
        }
    }

    [Fact]
    public async Task Operator_GetsAnyNegotiationAndTheGlobalList()
    {
        var supplier = await _app.ClientAsync("proveedor1@demo.test");
        var id = await SimulateAsync(supplier, "INV-001");
        var op = await _app.ClientAsync("operador@demo.test");

        var one = await op.GetAsync($"/api/v1/negotiations/{id}/pdf");
        var all = await op.GetAsync("/api/v1/negotiations/pdf");

        AssertPdf(one, $"negociacion-{id}.pdf");
        AssertPdf(all, "negociaciones-todas-2026-03-02.pdf");
        Assert.Contains(Short(id), PdfPlainText.Read(await all.Content.ReadAsByteArrayAsync()));
    }

    [Fact]
    public async Task List_FiltersByStatus_AndSupplierSeesOnlyOwn()
    {
        var one = await _app.ClientAsync("proveedor1@demo.test");
        var two = await _app.ClientAsync("proveedor2@demo.test");
        var quoted = await SimulateAsync(one, "INV-001");
        var confirmed = await SimulateAsync(one, "INV-002");
        await ConfirmAsync(one, confirmed);
        var foreign = await SimulateAsync(two, "INV-010");

        var onlyConfirmed = PdfPlainText.Read(await (await one.GetAsync("/api/v1/negotiations/pdf?status=CONFIRMED")).Content.ReadAsByteArrayAsync());
        var everything = await one.GetAsync("/api/v1/negotiations/pdf");
        var own = PdfPlainText.Read(await everything.Content.ReadAsByteArrayAsync());

        AssertPdf(everything, "negociaciones-todas-2026-03-02.pdf");
        Assert.Contains(Short(confirmed), onlyConfirmed);
        Assert.DoesNotContain(Short(quoted), onlyConfirmed);
        Assert.Contains(Short(quoted), own);
        Assert.Contains(Short(confirmed), own);
        Assert.DoesNotContain(Short(foreign), own);
    }

    [Fact]
    public async Task List_SameIdsAsTheJsonList()
    {
        var client = await _app.ClientAsync("proveedor1@demo.test");
        var a = await SimulateAsync(client, "INV-001");
        var b = await SimulateAsync(client, "INV-002");

        var page = await (await client.GetAsync("/api/v1/negotiations")).ReadRawAsync();
        var ids = page.GetProperty("data").EnumerateArray().Select(e => e.GetProperty("id").GetString()!).ToList();
        var text = PdfPlainText.Read(await (await client.GetAsync("/api/v1/negotiations/pdf")).Content.ReadAsByteArrayAsync());

        Assert.Equal(2, ids.Count);
        Assert.All(ids, i => Assert.Contains(Short(i), text));
        Assert.Contains(a, ids);
        Assert.Contains(b, ids);
    }

    [Fact]
    public async Task List_NoMatches_Returns200WithSinNegociaciones()
    {
        var client = await _app.ClientAsync("proveedor1@demo.test");

        var response = await client.GetAsync("/api/v1/negotiations/pdf?status=DISBURSED");

        AssertPdf(response, "negociaciones-disbursed-2026-03-02.pdf");
        Assert.Contains("Sin negociaciones", PdfPlainText.Read(await response.Content.ReadAsByteArrayAsync()));
    }

    [Theory]
    [InlineData("?page=1")]
    [InlineData("?pageSize=10")]
    [InlineData("?status=NOPE")]
    public async Task List_PagingOrUnknownStatus_Gets400(string query)
    {
        var client = await _app.ClientAsync("proveedor1@demo.test");

        var response = await client.GetAsync("/api/v1/negotiations/pdf" + query);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("VALIDATION_ERROR", (await response.ReadRawAsync()).GetProperty("code").GetString());
    }

    [Fact]
    public async Task List_ExactlyAtTheLimit_Gets200_AndOneMoreGets422WithContext()
    {
        var client = await _app.ClientAsync("proveedor1@demo.test");
        for (var i = 0; i < 100; i++)
        {
            await SimulateAsync(client, "INV-001"); // simular no reserva: la misma factura admite muchas cotizaciones
        }

        var atLimit = await client.GetAsync("/api/v1/negotiations/pdf");
        await SimulateAsync(client, "INV-001");
        var over = await client.GetAsync("/api/v1/negotiations/pdf");

        AssertPdf(atLimit, "negociaciones-todas-2026-03-02.pdf");
        Assert.Equal(HttpStatusCode.UnprocessableEntity, over.StatusCode);
        Assert.Equal("application/json", over.Content.Headers.ContentType!.MediaType);
        var body = await over.ReadRawAsync();
        Assert.Equal("EXPORT_TOO_LARGE", body.GetProperty("code").GetString());
        Assert.Equal("100", body.GetProperty("context").GetProperty("limit").GetString());
        Assert.Equal("101", body.GetProperty("context").GetProperty("count").GetString());
        Assert.True(body.TryGetProperty("correlationId", out _));
    }

    [Fact]
    public async Task Errors_StayJson_EvenWithAcceptPdf()
    {
        var client = await _app.ClientAsync("proveedor1@demo.test");
        var request = new HttpRequestMessage(HttpMethod.Get, $"/api/v1/negotiations/{Guid.NewGuid()}/pdf");
        request.Headers.Accept.ParseAdd("application/pdf");

        var response = await client.SendAsync(request);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal("application/json", response.Content.Headers.ContentType!.MediaType);
    }

    [Fact]
    public async Task AccentedPayerName_DoesNotBreakThePdf()
    {
        var client = await _app.ClientAsync("proveedor2@demo.test");
        var id = await SimulateAsync(client, "INV-010");
        var response = await client.GetAsync($"/api/v1/negotiations/{id}/pdf");

        AssertPdf(response, $"negociacion-{id}.pdf");
        Assert.Contains("Corporación", PdfPlainText.Read(await response.Content.ReadAsByteArrayAsync()));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Cors_AllowedOrigin_ExposesContentDispositionAndKeepsTheOtherHeaders(bool list)
    {
        var client = await _app.ClientAsync("proveedor1@demo.test");
        var id = await SimulateAsync(client, "INV-001");
        var request = new HttpRequestMessage(HttpMethod.Get, list ? "/api/v1/negotiations/pdf" : $"/api/v1/negotiations/{id}/pdf");
        request.Headers.Add("Origin", "http://localhost:4200");

        var response = await client.SendAsync(request);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("http://localhost:4200", response.Headers.GetValues("Access-Control-Allow-Origin").Single());
        var exposed = string.Join(",", response.Headers.GetValues("Access-Control-Expose-Headers"))
            .Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
        Assert.Contains("Content-Disposition", exposed, StringComparer.OrdinalIgnoreCase);
        Assert.Contains("X-Correlation-Id", exposed, StringComparer.OrdinalIgnoreCase);
        Assert.Contains("Idempotent-Replayed", exposed, StringComparer.OrdinalIgnoreCase);
        Assert.Contains("Retry-After", exposed, StringComparer.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task JsonErrors_OnBothPdfRoutes_CarryNoStore()
    {
        var supplier = await _app.ClientAsync("proveedor1@demo.test");
        var anonymous = await _app.ClientAsync();

        var notFound = await supplier.GetAsync($"/api/v1/negotiations/{Guid.NewGuid()}/pdf");
        var badQuery = await supplier.GetAsync("/api/v1/negotiations/pdf?status=NOPE");
        var unauthOne = await anonymous.GetAsync($"/api/v1/negotiations/{Guid.NewGuid()}/pdf");
        var unauthList = await anonymous.GetAsync("/api/v1/negotiations/pdf");

        Assert.Equal(HttpStatusCode.NotFound, notFound.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, badQuery.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, unauthOne.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, unauthList.StatusCode);
        foreach (var response in new[] { notFound, badQuery, unauthOne, unauthList })
        {
            Assert.Equal("application/json", response.Content.Headers.ContentType!.MediaType);
            Assert.Equal("no-store", response.Headers.CacheControl!.ToString());
        }
    }
}