using Microsoft.EntityFrameworkCore;
using Npgsql;
using ProntoPago.Infrastructure.Persistence.Entities;
using ProntoPago.Application.Ports;

namespace ProntoPago.Infrastructure.Persistence;

public sealed class EfIdempotencyStore(AppDbContext db) : IIdempotencyStore
{
    private const string InProgress = "IN_PROGRESS";
    private const string Completed = "COMPLETED";

    public async Task<bool> TryBeginAsync(string callerId, string key, string requestHash, string correlationId,
        DateTimeOffset now, DateTimeOffset lockedUntil, DateTimeOffset expiresAt, CancellationToken ct)
    {
        // La unicidad (caller_id, key) decide quién gana, sin leer antes (ADR-006 punto 5, ADR-019).
        try
        {
            db.IdempotencyKeys.Add(new IdempotencyKeyEntity
            {
                CallerId = callerId, Key = key, RequestHash = requestHash, Status = InProgress, CorrelationId = correlationId,
                LockedUntil = lockedUntil.ToUnixTimeMilliseconds(), CreatedAt = now.ToUnixTimeMilliseconds(),
                ExpiresAt = expiresAt.ToUnixTimeMilliseconds(),
            });
            await db.SaveChangesAsync(ct);
            return true;
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException { SqlState: "23505" })
        {
            return false; // ya existe: otro ganó
        }
        finally
        {
            db.ChangeTracker.Clear();
        }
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
