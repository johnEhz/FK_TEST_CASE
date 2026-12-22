using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace ProntoPago.IntegrationTests;

/// <summary>El refactor de controladores y clases estándar no cambia el JSON del contrato (docs/api/openapi.yaml): nombres y orden de campos.</summary>
public sealed class ContractShapeTests : IDisposable
{
    private readonly TestApp _app = new();

    public void Dispose() => _app.Dispose();

    private static string[] Names(JsonElement e) => e.EnumerateObject().Select(p => p.Name).ToArray();

    [Fact]
    public async Task Invoices_Supplier_KeepsContractFields()
    {
        var client = await _app.ClientAsync("proveedor1@demo.test");

        var json = await client.GetFromJsonAsync<JsonElement>("/api/v1/invoices");

        Assert.Equal(["valueDate", "items"], Names(json));
        Assert.Equal(["id", "amount", "dueDate", "status", "termDays", "eligible", "ineligibleReasons"], Names(json.GetProperty("items")[0]));
    }

    [Fact]
    public async Task Negotiations_Page_KeepsContractFieldsAndDefaults()
    {
        var client = await _app.ClientAsync("proveedor1@demo.test");
        var request = new HttpRequestMessage(HttpMethod.Post, "/api/v1/negotiations/simulate")
        {
            Content = JsonContent.Create(new { invoiceIds = new[] { "INV-001" } }),
        };
        request.Headers.Add("Idempotency-Key", "key-" + Guid.NewGuid().ToString("N"));
        Assert.Equal(HttpStatusCode.Created, (await client.SendAsync(request)).StatusCode);

        var json = await client.GetFromJsonAsync<JsonElement>("/api/v1/negotiations");

        Assert.Equal(["items", "page", "pageSize", "totalItems", "totalPages"], Names(json));
        Assert.Equal(1, json.GetProperty("page").GetInt32());
        Assert.Equal(20, json.GetProperty("pageSize").GetInt32());
        Assert.Equal(1, json.GetProperty("totalItems").GetInt32());
        Assert.Equal(
            ["id", "status", "supplierId", "valueDate", "createdAt", "expiresAt", "invoiceCount", "totals", "paymentUnconfirmed"],
            Names(json.GetProperty("items")[0]));
    }
}
