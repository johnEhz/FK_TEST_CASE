using Microsoft.Extensions.Options;
using Microsoft.Extensions.Time.Testing;
using ProntoPago.Application.Idempotency;
using ProntoPago.Infrastructure.Options;
using ProntoPago.Infrastructure.Security;
using ProntoPago.Infrastructure.Time;

namespace ProntoPago.UnitTests;

public sealed class RequestHasherTests
{
    private static string H(string body) => RequestHasher.Hash("POST", "/api/v1/negotiations/simulate", System.Text.Encoding.UTF8.GetBytes(body));

    [Fact]
    public void Hash_KeyOrderAndWhitespace_DoNotMatter() =>
        Assert.Equal(H("{\"a\":1,\"b\":2}"), H("{ \"b\": 2,\n \"a\": 1 }"));

    [Fact]
    public void Hash_InvoiceIdsOrder_DoesNotMatter() =>
        Assert.Equal(H("{\"invoiceIds\":[\"INV-002\",\"INV-001\"]}"), H("{\"invoiceIds\":[\"INV-001\",\"INV-002\"]}"));

    [Fact]
    public void Hash_OtherArrayOrder_Matters() =>
        Assert.NotEqual(H("{\"x\":[1,2]}"), H("{\"x\":[2,1]}"));

    [Fact]
    public void Hash_DifferentContent_Differs()
    {
        Assert.NotEqual(H("{\"invoiceIds\":[\"INV-001\"]}"), H("{\"invoiceIds\":[\"INV-002\"]}"));
        Assert.NotEqual(
            RequestHasher.Hash("POST", "/api/v1/negotiations/1/confirm", []),
            RequestHasher.Hash("POST", "/api/v1/negotiations/2/confirm", []));
    }

    [Fact]
    public void Hash_NotJson_DoesNotThrow() => Assert.NotEmpty(H("not json"));
}
