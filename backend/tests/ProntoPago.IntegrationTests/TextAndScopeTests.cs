using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using ProntoPago.Application.Ports;

namespace ProntoPago.IntegrationTests;

public sealed class TextAndScopeTests : IDisposable
{
    private readonly TestApp _app = new();

    public void Dispose() => _app.Dispose();

    [Fact]
    public async Task ErrorMessages_AreCorrectSpanishText_WithoutDoubleEncoding()
    {
        var client = await _app.ClientAsync();

        var login = await client.PostAsJsonAsync("/api/v1/auth/login", new { email = "nadie@demo.test", password = "no-no-no-no" });
        var unauthenticated = await client.GetAsync("/api/v1/credit");

        Assert.Equal("Credenciales inválidas.", (await login.ReadJsonAsync()).GetProperty("message").GetString());
        Assert.Equal("Se requiere un token válido.", (await unauthenticated.ReadJsonAsync()).GetProperty("message").GetString());
    }

    [Fact]
    public async Task ErrorBody_WritesNonAsciiAsUtf8_AndStillEscapesHtmlChars()
    {
        var client = await _app.ClientAsync();

        var login = await client.PostAsJsonAsync("/api/v1/auth/login", new { email = "nadie@demo.test", password = "no-no-no-no" });
        var raw = await login.Content.ReadAsByteArrayAsync();
        var text = System.Text.Encoding.UTF8.GetString(raw);

        Assert.Equal("application/json; charset=utf-8", login.Content.Headers.ContentType?.ToString());
        Assert.Contains("\"message\":\"Credenciales inválidas.\"", text);
        Assert.DoesNotContain("\\u00", text);
        Assert.Equal("\\u003C\\u003E\\u0026\\u0027", System.Text.Json.JsonSerializer.Serialize("<>&'", ProntoPago.Api.Http.ApiJson.ErrorOptions).Trim('"'));
    }

    [Fact]
    public async Task IdempotentReplay_WithAccents_IsByteIdenticalToOriginal()
    {
        var client = await _app.ClientAsync("proveedor1@demo.test");
        var key = "key-" + Guid.NewGuid().ToString("N");
        HttpRequestMessage Simulate()
        {
            var r = new HttpRequestMessage(HttpMethod.Post, "/api/v1/negotiations/simulate") { Content = JsonContent.Create(new { invoiceIds = new[] { "INV-005" } }) };
            r.Headers.Add("Idempotency-Key", key);
            return r;
        }

        var first = await client.SendAsync(Simulate());
        var second = await client.SendAsync(Simulate());
        var firstBytes = await first.Content.ReadAsByteArrayAsync();
        var secondBytes = await second.Content.ReadAsByteArrayAsync();

        Assert.True(second.Headers.Contains("Idempotent-Replayed"));
        Assert.Equal(firstBytes, secondBytes);
        Assert.DoesNotContain("\\u00", System.Text.Encoding.UTF8.GetString(secondBytes));
    }

    [Fact]
    public async Task BusinessErrorsAndAudit_AreCorrectSpanishText()
    {
        var client = await _app.ClientAsync("proveedor1@demo.test");
        HttpRequestMessage Simulate(string id)
        {
            var r = new HttpRequestMessage(HttpMethod.Post, "/api/v1/negotiations/simulate") { Content = JsonContent.Create(new { invoiceIds = new[] { id } }) };
            r.Headers.Add("Idempotency-Key", "key-" + Guid.NewGuid().ToString("N"));
            return r;
        }

        var rejected = await (await client.SendAsync(Simulate("INV-005"))).Content.ReadFromJsonAsync<JsonElement>();
        await client.SendAsync(Simulate("INV-001"));
        using var conn = _app.OpenRaw();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT note FROM audit_log LIMIT 1";

        Assert.Equal("Una o más facturas no son elegibles. No se creó ninguna negociación.", rejected.GetProperty("message").GetString());
        Assert.Equal("El plazo es menor a 10 días.", rejected.GetProperty("invoices")[0].GetProperty("message").GetString());
        Assert.Equal("Cotización creada", (string?)cmd.ExecuteScalar());
    }

    [Fact]
    public async Task IdempotencyScope_CompleteWhenKeyIsNotInProgress_Fails()
    {
        using var scope = _app.Services.CreateScope();
        var idempotency = scope.ServiceProvider.GetRequiredService<IIdempotencyScope>();
        idempotency.Begin("U-001", "key-that-does-not-exist");

        await Assert.ThrowsAsync<ProntoPago.Application.Ports.IdempotencyKeyLostException>(() => idempotency.CompleteAsync(201, "{}", CancellationToken.None));
    }
}
