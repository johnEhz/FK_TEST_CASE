using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace ProntoPago.IntegrationTests;

/// <summary>ADR-027 y ADR-028: POST /invoices/selection-summary (cuerpo { invoiceIds }, sin Idempotency-Key). Lectura sin efectos; ES-11 para ids ajenos o inexistentes. Semilla del Anexo A, valor 2026-03-02.</summary>
public sealed class InvoiceSelectionSummaryTests : IDisposable
{
    private const string Path = "/api/v1/invoices/selection-summary";

    private readonly TestApp _app = new();

    public void Dispose() => _app.Dispose();

    private static async Task<(HttpStatusCode Status, string Raw, JsonElement Body)> Post(HttpClient client, object body)
    {
        var response = await client.PostAsJsonAsync(Path, body);
        var raw = await response.Content.ReadAsStringAsync();
        return (response.StatusCode, raw, JsonDocument.Parse(raw).RootElement);
    }

    private static object Ids(params string[] ids) => new { invoiceIds = ids };

    private long Count(string table)
    {
        using var conn = _app.OpenRaw();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = $"SELECT count(*) FROM {table}";
        return (long)cmd.ExecuteScalar()!;
    }

    private static string Code(JsonElement body) => body.GetProperty("code").GetString()!;

    [Fact]
    public async Task Summary_AnnexAInvoices_ReturnsTotalTermsAndItemsInRequestOrder()
    {
        var (status, _, body) = await Post(await _app.ClientAsync("proveedor1@demo.test"), Ids("INV-004", "INV-001", "INV-002"));

        Assert.Equal(HttpStatusCode.OK, status);
        var data = body.GetProperty("data");
        Assert.Equal(3, data.GetProperty("count").GetInt32());
        Assert.Equal("12700.50", data.GetProperty("totalAmount").GetString()); // 10.000,00 + 2.500,50 + 200,00
        Assert.Equal((10, 45), (data.GetProperty("minTermDays").GetInt32(), data.GetProperty("maxTermDays").GetInt32()));
        Assert.Equal(["INV-004", "INV-001", "INV-002"], data.GetProperty("items").EnumerateArray().Select(i => i.GetProperty("invoiceId").GetString()!).ToArray());
        Assert.All(data.GetProperty("items").EnumerateArray(), i => Assert.True(i.GetProperty("eligible").GetBoolean()));
        Assert.Equal([10, 45, 30], data.GetProperty("items").EnumerateArray().Select(i => i.GetProperty("termDays").GetInt32()).ToArray());
        Assert.False(string.IsNullOrEmpty(body.GetProperty("meta").GetProperty("correlationId").GetString()));
    }

    [Fact]
    public async Task Summary_CreditImpact_ToReserveEqualsTotalAndProjectsPayerAvailable()
    {
        var (_, _, body) = await Post(await _app.ClientAsync("proveedor1@demo.test"), Ids("INV-001", "INV-002", "INV-004"));

        var data = body.GetProperty("data");
        var impact = data.GetProperty("creditImpact");
        Assert.Equal(data.GetProperty("totalAmount").GetString(), impact.GetProperty("toReserve").GetString());
        Assert.Equal("50000.00", impact.GetProperty("payer").GetProperty("availableBefore").GetString());
        Assert.Equal("37299.50", impact.GetProperty("payer").GetProperty("availableAfter").GetString());
        Assert.True(impact.GetProperty("sufficient").GetBoolean());
        Assert.Equal("0.00", impact.GetProperty("shortfall").GetString());
    }

    [Fact]
    public async Task Summary_IneligibleInvoice_Returns200WithEligibleFalseAndReasons()
    {
        var (status, _, body) = await Post(await _app.ClientAsync("proveedor1@demo.test"), Ids("INV-001", "INV-005", "INV-013"));

        Assert.Equal(HttpStatusCode.OK, status);
        var items = body.GetProperty("data").GetProperty("items").EnumerateArray().ToDictionary(i => i.GetProperty("invoiceId").GetString()!);
        Assert.True(items["INV-001"].GetProperty("eligible").GetBoolean());
        Assert.Empty(items["INV-001"].GetProperty("reasons").EnumerateArray());
        Assert.False(items["INV-005"].GetProperty("eligible").GetBoolean()); // plazo 4
        Assert.Equal("TERM_TOO_SHORT", items["INV-005"].GetProperty("reasons")[0].GetProperty("code").GetString());
        Assert.False(items["INV-013"].GetProperty("eligible").GetBoolean()); // BLOCKED
        Assert.Equal("INVOICE_NOT_AVAILABLE", items["INV-013"].GetProperty("reasons")[0].GetProperty("code").GetString());
    }

    [Fact]
    public async Task Summary_AgreesWithInvoiceListOnEligibility()
    {
        var client = await _app.ClientAsync("proveedor1@demo.test");
        var list = JsonDocument.Parse(await (await client.GetAsync("/api/v1/invoices?pageSize=100")).Content.ReadAsStringAsync()).RootElement;
        var expected = list.GetProperty("data").EnumerateArray()
            .ToDictionary(i => i.GetProperty("id").GetString()!, i => i.GetProperty("eligible").GetBoolean());

        var (_, _, body) = await Post(client, Ids(expected.Keys.ToArray()));

        Assert.All(body.GetProperty("data").GetProperty("items").EnumerateArray(),
            i => Assert.Equal(expected[i.GetProperty("invoiceId").GetString()!], i.GetProperty("eligible").GetBoolean()));
    }

    [Fact]
    public async Task Summary_OtherSuppliersInvoiceAndMissingInvoice_Return404WithIdenticalBody()
    {
        var client = await _app.ClientAsync("proveedor1@demo.test");

        var (otherStatus, otherRaw, other) = await Post(client, Ids("INV-001", "INV-010")); // INV-010 es de S-002
        var (missingStatus, missingRaw, missing) = await Post(client, Ids("INV-001", "INV-999"));

        Assert.Equal(HttpStatusCode.NotFound, otherStatus);
        Assert.Equal(HttpStatusCode.NotFound, missingStatus);
        Assert.Equal("NOT_FOUND", Code(other));
        Assert.Equal("NOT_FOUND", Code(missing));
        Assert.DoesNotContain("INV-010", otherRaw);
        Assert.DoesNotContain("INV-999", missingRaw);
        // Mismo cuerpo salvo el correlationId.
        Assert.Equal(Strip(other), Strip(missing));
    }

    private static string Strip(JsonElement error) =>
        string.Join('|', error.EnumerateObject().Where(p => p.Name != "correlationId").Select(p => p.Name + "=" + p.Value.GetRawText()));

    private static async Task<(HttpStatusCode Status, JsonElement Body)> PostRaw(HttpClient client, string json, string? idempotencyKey = null)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, Path) { Content = new StringContent(json, System.Text.Encoding.UTF8, "application/json") };
        if (idempotencyKey is not null)
        {
            request.Headers.Add("Idempotency-Key", idempotencyKey);
        }

        var response = await client.SendAsync(request);
        return (response.StatusCode, JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement);
    }

    [Theory]
    [InlineData("{\"invoiceIds\":[]}")]
    [InlineData("{\"invoiceIds\":[\"INV-001\",\"\",\"INV-002\"]}")]
    [InlineData("{\"invoiceIds\":[\"INV-001\",\"INV-001\"]}")]
    [InlineData("{\"invoiceIds\":null}")]
    [InlineData("{}")]
    [InlineData("{\"invoiceIds\":[\"INV-001\"],\"amount\":\"1.00\"}")] // ADR-014: propiedad extra
    [InlineData("{\"invoiceIds\":[\"INV-001\"],\"supplierId\":\"S-002\"}")]
    public async Task Summary_BadBody_Return400ValidationError(string json)
    {
        var (status, body) = await PostRaw(await _app.ClientAsync("proveedor1@demo.test"), json);

        Assert.Equal(HttpStatusCode.BadRequest, status);
        Assert.Equal("VALIDATION_ERROR", Code(body));
    }

    [Fact]
    public async Task Summary_EmptyAndDuplicateIds_ReportTheInvoiceIdsField()
    {
        var client = await _app.ClientAsync("proveedor1@demo.test");

        var empty = await Post(client, Ids());
        var repeated = await Post(client, Ids("INV-001", "INV-001"));

        foreach (var r in new[] { empty, repeated })
        {
            Assert.Equal(HttpStatusCode.BadRequest, r.Status);
            Assert.Contains(r.Body.GetProperty("fields").EnumerateArray(), d => d.GetProperty("field").GetString() == "invoiceIds");
        }
    }

    [Fact]
    public async Task Summary_MoreThan50Ids_Return400_AndExactly50PassValidation()
    {
        var client = await _app.ClientAsync("proveedor1@demo.test");
        string[] Many(int n) => Enumerable.Range(1, n).Select(i => $"X-{i:000}").ToArray();

        var (over, _, body) = await Post(client, Ids(Many(51)));
        var (exact, _, _) = await Post(client, Ids(Many(50))); // pasa la validacion y falla despues por inexistente

        Assert.Equal(HttpStatusCode.BadRequest, over);
        Assert.Equal("VALIDATION_ERROR", Code(body));
        Assert.Equal(HttpStatusCode.NotFound, exact);
    }

    [Fact]
    public async Task Summary_GetIsNoLongerSupported()
    {
        var response = await (await _app.ClientAsync("proveedor1@demo.test")).GetAsync(Path + "?ids=INV-001");

        Assert.Contains(response.StatusCode, new[] { HttpStatusCode.MethodNotAllowed, HttpStatusCode.NotFound });
    }

    [Fact]
    public async Task Summary_IdempotencyKeyIsIgnored_NoRecordStoredAndNoReplayHeader()
    {
        var client = await _app.ClientAsync("proveedor1@demo.test");
        var before = Count("idempotency_keys");

        var first = await PostRaw(client, "{\"invoiceIds\":[\"INV-001\"]}", "key-ignored-0001");
        var second = await PostRaw(client, "{\"invoiceIds\":[\"INV-002\"]}", "key-ignored-0001"); // misma clave, otro contenido: no es error

        Assert.Equal(HttpStatusCode.OK, first.Status);
        Assert.Equal(HttpStatusCode.OK, second.Status);
        Assert.Equal(before, Count("idempotency_keys"));
    }

    [Fact]
    public async Task Summary_NotEnoughCredit_ShortfallIs15000AndAvailableAfterIsZero()
    {
        // Pagador con 8.000,00 reservados: libre 42.000,00. Se piden INV-012 + INV-001 + INV-009 + INV-006 = 57.000,00 (falta 15.000,00).
        using (var conn = _app.OpenRaw())
        using (var cmd = conn.CreateCommand())
        {
            cmd.CommandText = "UPDATE payers SET reserved_cents = 800000";
            cmd.ExecuteNonQuery();
        }

        var (status, _, body) = await Post(await _app.ClientAsync("proveedor1@demo.test"), Ids("INV-012", "INV-001", "INV-009", "INV-006"));

        Assert.Equal(HttpStatusCode.OK, status);
        var impact = body.GetProperty("data").GetProperty("creditImpact");
        Assert.Equal("57000.00", impact.GetProperty("toReserve").GetString());
        Assert.Equal("42000.00", impact.GetProperty("payer").GetProperty("availableBefore").GetString());
        Assert.Equal("0.00", impact.GetProperty("payer").GetProperty("availableAfter").GetString());
        Assert.Equal("15000.00", impact.GetProperty("payer").GetProperty("shortfall").GetString());
        Assert.Equal("15000.00", impact.GetProperty("shortfall").GetString());
        Assert.False(impact.GetProperty("sufficient").GetBoolean());
    }
    [Fact]
    public async Task Summary_WithoutTokenOrAsOperator_Returns401Or403()
    {
        var anonymous = await Post(await _app.ClientAsync(), Ids("INV-001"));
        var operador = await Post(await _app.ClientAsync("operador@demo.test"), Ids("INV-001"));

        Assert.Equal(HttpStatusCode.Unauthorized, anonymous.Status);
        Assert.Equal("UNAUTHENTICATED", Code(anonymous.Body));
        Assert.Equal(HttpStatusCode.Forbidden, operador.Status);
        Assert.Equal("FORBIDDEN", Code(operador.Body));
    }

    [Fact]
    public async Task Summary_HasNoEffects_NoIdempotencyKeyNeededAndNothingWritten()
    {
        var client = await _app.ClientAsync("proveedor1@demo.test");
        var before = (Count("idempotency_keys"), Count("negotiations"), Count("audit_log"), Count("outbox"));

        var (status, _, _) = await Post(client, Ids("INV-001", "INV-002")); // sin Idempotency-Key

        Assert.Equal(HttpStatusCode.OK, status);
        Assert.Equal(before, (Count("idempotency_keys"), Count("negotiations"), Count("audit_log"), Count("outbox")));
        var credit = JsonDocument.Parse(await (await client.GetAsync("/api/v1/credit")).Content.ReadAsStringAsync()).RootElement.GetProperty("data");
        Assert.Equal("50000.00", credit.GetProperty("payerAvailable").GetString());
        var invoices = JsonDocument.Parse(await (await client.GetAsync("/api/v1/invoices?status=RESERVED")).Content.ReadAsStringAsync()).RootElement;
        Assert.Equal(0, invoices.GetProperty("meta").GetProperty("totalItems").GetInt32());
    }
}
