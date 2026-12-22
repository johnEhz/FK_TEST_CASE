using ProntoPago.Application.Ports;
using ProntoPago.Infrastructure.Persistence;

namespace ProntoPago.IntegrationTests;

/// <summary>Descarta la finalización del middleware para probar que la respuesta ya se guardó con los efectos (A-01).</summary>
public sealed class CompletionDroppedStore(EfIdempotencyStore inner) : IIdempotencyStore
{
    public Task<bool> TryBeginAsync(string callerId, string key, string requestHash, string correlationId,
        DateTimeOffset now, DateTimeOffset lockedUntil, DateTimeOffset expiresAt, CancellationToken ct) =>
        inner.TryBeginAsync(callerId, key, requestHash, correlationId, now, lockedUntil, expiresAt, ct);

    public Task<IdempotencyRecord?> GetAsync(string callerId, string key, CancellationToken ct) => inner.GetAsync(callerId, key, ct);

    public Task<bool> TryTakeOverAsync(string callerId, string key, string requestHash,
        DateTimeOffset now, DateTimeOffset lockedUntil, CancellationToken ct) =>
        inner.TryTakeOverAsync(callerId, key, requestHash, now, lockedUntil, ct);

    public Task CompleteAsync(string callerId, string key, int responseStatus, string responseBody, CancellationToken ct) =>
        Task.CompletedTask;

    public Task ReleaseAsync(string callerId, string key, CancellationToken ct) => inner.ReleaseAsync(callerId, key, ct);

    public Task<int> PurgeExpiredAsync(DateTimeOffset now, CancellationToken ct) => inner.PurgeExpiredAsync(now, ct);
}
