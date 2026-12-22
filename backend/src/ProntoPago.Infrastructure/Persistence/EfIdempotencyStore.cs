using Microsoft.EntityFrameworkCore;
using ProntoPago.Application.Ports;

namespace ProntoPago.Infrastructure.Persistence;

public sealed class EfIdempotencyStore(AppDbContext db) : IIdempotencyStore
{
    private const string InProgress = "IN_PROGRESS";
    private const string Completed = "COMPLETED";

    public async Task<bool> TryBeginAsync(string callerId, string key, string requestHash, string correlationId,
        DateTimeOffset now, DateTimeOffset lockedUntil, DateTimeOffset expiresAt, CancellationToken ct)
    {
        // La unicidad (caller_id, key) decide quién gana, sin leer antes (ADR-006 punto 5).
        var lockMs = lockedUntil.ToUnixTimeMilliseconds();
        var nowMs = now.ToUnixTimeMilliseconds();
        var expMs = expiresAt.ToUnixTimeMilliseconds();
        var rows = await db.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO idempotency_keys (caller_id, "key", request_hash, status, correlation_id, locked_until, created_at, expires_at)
            VALUES ({callerId}, {key}, {requestHash}, {InProgress}, {correlationId}, {lockMs}, {nowMs}, {expMs})
            ON CONFLICT (caller_id, "key") DO NOTHING
            """, ct);
        return rows == 1;
    }

    public async Task<IdempotencyRecord?> GetAsync(string callerId, string key, CancellationToken ct)
    {
        var r = await db.IdempotencyKeys.AsNoTracking()
            .FirstOrDefaultAsync(x => x.CallerId == callerId && x.Key == key, ct);
        return r is null
            ? null
            : new IdempotencyRecord(r.CallerId, r.Key, r.RequestHash,
                r.Status == Completed ? IdempotencyStatus.Completed : IdempotencyStatus.InProgress,
                r.ResponseStatus, r.ResponseBody, DateTimeOffset.FromUnixTimeMilliseconds(r.LockedUntil));
    }

    public async Task<bool> TryTakeOverAsync(string callerId, string key, string requestHash,
        DateTimeOffset now, DateTimeOffset lockedUntil, CancellationToken ct)
    {
        var nowMs = now.ToUnixTimeMilliseconds();
        var lockMs = lockedUntil.ToUnixTimeMilliseconds();
        var rows = await db.IdempotencyKeys
            .Where(x => x.CallerId == callerId && x.Key == key && x.Status == InProgress
                        && x.LockedUntil < nowMs && x.RequestHash == requestHash)
            .ExecuteUpdateAsync(s => s.SetProperty(x => x.LockedUntil, lockMs), ct);
        return rows == 1;
    }

    public async Task CompleteAsync(string callerId, string key, int responseStatus, string responseBody, CancellationToken ct) =>
        await TryCompleteAsync(callerId, key, responseStatus, responseBody, ct);

    /// <summary>True si la fila estaba IN_PROGRESS y quedó COMPLETED. False si ya estaba completa o ya no es nuestra.</summary>
    public async Task<bool> TryCompleteAsync(string callerId, string key, int responseStatus, string responseBody, CancellationToken ct) =>
        await db.IdempotencyKeys
            .Where(x => x.CallerId == callerId && x.Key == key && x.Status == InProgress)
            .ExecuteUpdateAsync(s => s
                .SetProperty(x => x.Status, Completed)
                .SetProperty(x => x.ResponseStatus, responseStatus)
                .SetProperty(x => x.ResponseBody, responseBody), ct) == 1;

    public async Task ReleaseAsync(string callerId, string key, CancellationToken ct) =>
        await db.IdempotencyKeys
            .Where(x => x.CallerId == callerId && x.Key == key && x.Status == InProgress)
            .ExecuteDeleteAsync(ct);

    public async Task<int> PurgeExpiredAsync(DateTimeOffset now, CancellationToken ct)
    {
        var nowMs = now.ToUnixTimeMilliseconds();
        return await db.IdempotencyKeys.Where(x => x.ExpiresAt < nowMs).ExecuteDeleteAsync(ct);
    }
}

/// <summary>Guarda la respuesta usando el mismo DbContext (y por tanto la misma transacción) que los efectos.</summary>
public sealed class EfIdempotencyScope(EfIdempotencyStore store) : IIdempotencyScope
{
    private string? _caller;
    private string? _key;

    public bool IsActive => _caller is not null;

    public void Begin(string callerId, string key) => (_caller, _key) = (callerId, key);

    /// <summary>Falla si la fila ya no está IN_PROGRESS (otra solicitud la tomó): la transacción de los efectos se revierte.</summary>
    public async Task CompleteAsync(int responseStatus, string responseBody, CancellationToken ct)
    {
        if (!await store.TryCompleteAsync(_caller!, _key!, responseStatus, responseBody, ct))
        {
            throw new InvalidOperationException("La clave de idempotencia ya no está en curso; se revierte la operación.");
        }
    }
}
