using System.Net.Http.Json;
using System.Text.Json;

namespace ProntoPago.IntegrationTests;

/// <summary>GET /credit sigue el esquema del contrato de cada rol, sin campos del otro rol (ni en null).</summary>
public sealed class CreditContractTests : IDisposable
{
    private readonly TestApp _app = new();

    public void Dispose() => _app.Dispose();

    private static async Task<string[]> FieldsAsync(HttpClient client)
    {
        var json = await client.GetFromJsonAsync<JsonElement>("/api/v1/credit");
        return json.GetProperty("data").EnumerateObject().Select(p => p.Name).Order().ToArray();
    }

    [Fact]
    public async Task Credit_Supplier_HasOnlySupplierCreditViewFields() =>
        Assert.Equal(["payerAvailable", "payerLimit", "supplier", "view"], await FieldsAsync(await _app.ClientAsync("proveedor1@demo.test")));

    [Fact]
    public async Task Credit_Operator_HasOnlyOperatorCreditViewFields() =>
        Assert.Equal(["payer", "suppliers", "view"], await FieldsAsync(await _app.ClientAsync("operador@demo.test")));
}