using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using ProntoPago.Application.Ports;

namespace ProntoPago.IntegrationTests;

public sealed class IdempotencyTests : IDisposable
{
    private readonly TestApp _app = new();

    public void Dispose() => _app.Dispose();

    private static HttpRequestMessage Post(string name, string? key, string? body = null, int? delayMs = null)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, "/api/v1/test/echo")
        {
            Content = new StringContent(body ?? $"{{\"name\":\"{name}\"}}", Encoding.UTF8, "application/json"),
        };
        if (key is not null)
        {
            request.Headers.Add("Idempotency-Key", key);
        }

        if (delayMs is not null)
        {
            request.Headers.Add("X-Delay-Ms", delayMs.ToString());
        }

        return request;
    }

    private static string Unique() => Guid.NewGuid().ToString("N");

    [Fact]
    public async Task Post_SameKeySameBody_ReturnsSameResponseWithoutNewEffects()
    {
        var client = await _app.ClientAsync("proveedor1@demo.test");
        var name = "same-" + Unique();
        var key = "key-" + Unique();

        var first = await client.SendAsync(Post(name, key));
        var second = await client.SendAsync(Post(name, key));

        Assert.Equal(HttpStatusCode.OK, first.StatusCode);
        Assert.Equal(HttpStatusCode.OK, second.StatusCode);
        Assert.Equal(await first.Content.ReadAsStringAsync(), await second.Content.ReadAsStringAsync());
        Assert.False(first.Headers.Contains("Idempotent-Replayed"));
        Assert.Equal("true", second.Headers.GetValues("Idempotent-Replayed").Single());
        Assert.Equal(1, TestEchoController.Effects[name]);
    }

    [Fact]
    public async Task Post_SameKeyOtherBody_ReturnsKeyReusedAndNoEffect()
    {
        var client = await _app.ClientAsync("proveedor1@demo.test");
        var key = "key-" + Unique();
        var a = "a-" + Unique();
        var b = "b-" + Unique();

        await client.SendAsync(Post(a, key));
        var response = await client.SendAsync(Post(b, key));

        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
        Assert.Equal("IDEMPOTENCY_KEY_REUSED", (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("code").GetString());
        Assert.False(TestEchoController.Effects.ContainsKey(b));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("   ")]
    public async Task Post_WithoutKey_ReturnsKeyRequiredEvenWithInvalidBody(string? key)
    {
        var client = await _app.ClientAsync("proveedor1@demo.test");
        var request = Post("x", key, body: "{\"amount\":5}");
        if (key is not null)
        {
            request.Headers.Add("Idempotency-Key", key);
        }

        var response = await client.SendAsync(request);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var json = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("IDEMPOTENCY_KEY_REQUIRED", json.GetProperty("code").GetString());
        Assert.False(string.IsNullOrEmpty(json.GetProperty("correlationId").GetString()));
    }

    [Fact]
    public async Task Post_ParallelSameKey_ExecutesEffectOnce()
    {
        var client = await _app.ClientAsync("proveedor1@demo.test");
        var name = "par-" + Unique();
        var key = "key-" + Unique();

        var responses = await Task.WhenAll(Enumerable.Range(0, 20)
            .Select(_ => client.SendAsync(Post(name, key, delayMs: 300))));

        Assert.Equal(1, TestEchoController.Effects[name]);
        Assert.All(responses, r => Assert.True(r.StatusCode is HttpStatusCode.OK or HttpStatusCode.Conflict));
        Assert.Contains(responses, r => r.StatusCode == HttpStatusCode.OK);
        var bodies = new HashSet<string>();
        foreach (var r in responses.Where(r => r.StatusCode == HttpStatusCode.OK))
        {
            bodies.Add(await r.Content.ReadAsStringAsync());
        }

        Assert.Single(bodies);
    }

    [Fact]
    public async Task Post_BusinessConflict_IsStoredAndReplayed()
    {
        var client = await _app.ClientAsync("proveedor1@demo.test");
        var name = "conflict-" + Unique();
        var key = "key-" + Unique();

        var first = await client.SendAsync(Post(name, key));
        var second = await client.SendAsync(Post(name, key));

        Assert.Equal(HttpStatusCode.Conflict, first.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, second.StatusCode);
        Assert.Equal("true", second.Headers.GetValues("Idempotent-Replayed").Single());
        Assert.Equal(1, TestEchoController.Effects[name]);
    }

    [Fact]
    public async Task Post_InvalidBody_ReleasesKeySoItCanBeCorrected()
    {
        var client = await _app.ClientAsync("proveedor1@demo.test");
        var key = "key-" + Unique();
        var name = "fix-" + Unique();

        var bad = await client.SendAsync(Post(name, key, body: $"{{\"name\":\"{name}\",\"amount\":10}}"));
        var good = await client.SendAsync(Post(name, key));

        Assert.Equal(HttpStatusCode.BadRequest, bad.StatusCode);
        Assert.Equal("VALIDATION_ERROR", (await bad.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("code").GetString());
        Assert.Equal(HttpStatusCode.OK, good.StatusCode);
    }

    [Fact]
    public async Task Post_UnexpectedError_Returns500WithoutDetailAndReleasesKey()
    {
        var client = await _app.ClientAsync("proveedor1@demo.test");
        var key = "key-" + Unique();

        var response = await client.SendAsync(Post("boom-" + Unique(), key));
        var text = await response.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
        Assert.Contains("INTERNAL_ERROR", text);
        Assert.DoesNotContain("detalle interno", text);
        using var scope = _app.Services.CreateScope();
        var store = scope.ServiceProvider.GetRequiredService<IIdempotencyStore>();
        Assert.Null(await store.GetAsync("U-001", key, CancellationToken.None));
    }

    [Fact]
    public async Task Post_SameKeyDifferentCallers_DoNotCollide()
    {
        var one = await _app.ClientAsync("proveedor1@demo.test");
        var two = await _app.ClientAsync("proveedor2@demo.test");
        var key = "key-" + Unique();
        var name = "multi-" + Unique();

        var r1 = await one.SendAsync(Post(name, key));
        var r2 = await two.SendAsync(Post(name, key));

        Assert.Equal(HttpStatusCode.OK, r1.StatusCode);
        Assert.Equal(HttpStatusCode.OK, r2.StatusCode);
        Assert.False(r2.Headers.Contains("Idempotent-Replayed"));
        Assert.Equal(2, TestEchoController.Effects[name]);
    }

    [Fact]
    public async Task Post_OrphanKeyWithExpiredLock_IsTakenOverAndExecuted()
    {
        var client = await _app.ClientAsync("proveedor1@demo.test");
        var name = "orphan-" + Unique();
        var key = "key-" + Unique();
        var body = $"{{\"name\":\"{name}\"}}";
        var hash = ProntoPago.Application.Idempotency.RequestHasher.Hash("POST", "/api/v1/test/echo", Encoding.UTF8.GetBytes(body));
        using (var scope = _app.Services.CreateScope())
        {
            var store = scope.ServiceProvider.GetRequiredService<IIdempotencyStore>();
            var past = DateTimeOffset.UtcNow.AddMinutes(-5);
            Assert.True(await store.TryBeginAsync("U-001", key, hash, "c", past, past, past.AddHours(24), CancellationToken.None));
        }

        var response = await client.SendAsync(Post(name, key, body));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(1, TestEchoController.Effects[name]);
    }

    [Fact]
    public async Task Post_InvalidKeyFormat_ReturnsValidationError()
    {
        var client = await _app.ClientAsync("proveedor1@demo.test");

        var response = await client.SendAsync(Post("x", "short"));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("VALIDATION_ERROR", (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("code").GetString());
    }

    [Fact]
    public async Task Post_WithoutToken_Returns401BeforeKeyCheck()
    {
        var client = await _app.ClientAsync();

        var response = await client.SendAsync(Post("x", null));

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Equal("UNAUTHENTICATED", (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("code").GetString());
        Assert.Equal("Bearer", response.Headers.WwwAuthenticate.ToString());
    }
}
