using Microsoft.Extensions.DependencyInjection;
using ProntoPago.Application.Ports;

namespace ProntoPago.IntegrationTests;

public sealed class IdempotencyStoreTests : IDisposable
{
    private readonly TestApp _app = new();

    public void Dispose() => _app.Dispose();

    [Fact]
    public async Task PurgeExpiredAsync_RemovesOnlyExpiredKeys()
    {
        using var scope = _app.Services.CreateScope();
        var store = scope.ServiceProvider.GetRequiredService<IIdempotencyStore>();
        var now = DateTimeOffset.UtcNow;
        var expired = "key-" + Guid.NewGuid().ToString("N");
        var alive = "key-" + Guid.NewGuid().ToString("N");
        Assert.True(await store.TryBeginAsync("U-001", expired, "h", "c", now.AddHours(-25), now.AddHours(-25), now.AddHours(-1), CancellationToken.None));
        Assert.True(await store.TryBeginAsync("U-001", alive, "h", "c", now, now, now.AddHours(24), CancellationToken.None));

        var purged = await store.PurgeExpiredAsync(now, CancellationToken.None);

        Assert.Equal(1, purged);
        Assert.Null(await store.GetAsync("U-001", expired, CancellationToken.None));
        Assert.NotNull(await store.GetAsync("U-001", alive, CancellationToken.None));
    }

    [Fact]
    public async Task ReleaseAsync_CompletedKey_IsNotDeleted()
    {
        using var scope = _app.Services.CreateScope();
        var store = scope.ServiceProvider.GetRequiredService<IIdempotencyStore>();
        var now = DateTimeOffset.UtcNow;
        var key = "key-" + Guid.NewGuid().ToString("N");
        Assert.True(await store.TryBeginAsync("U-001", key, "h", "c", now, now.AddSeconds(30), now.AddHours(24), CancellationToken.None));
        await store.CompleteAsync("U-001", key, 200, "{}", CancellationToken.None);

        await store.ReleaseAsync("U-001", key, CancellationToken.None);

        Assert.NotNull(await store.GetAsync("U-001", key, CancellationToken.None));
    }
}
