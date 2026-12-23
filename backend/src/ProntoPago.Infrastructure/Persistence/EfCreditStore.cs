using Microsoft.EntityFrameworkCore;
using ProntoPago.Application.Ports;
using ProntoPago.Domain.Errors;
using ProntoPago.Infrastructure.Persistence.Entities;

namespace ProntoPago.Infrastructure.Persistence;

public sealed class EfCreditStore(AppDbContext db) : ICreditStore
{
    public async Task<PayerCreditData> GetPayerAsync(CancellationToken ct) =>
        await db.Payers.AsNoTracking()
            .Select(p => new PayerCreditData(p.Id, p.Name, p.LimitCents / 100m, p.ReservedCents / 100m, p.UsedCents / 100m)).SingleAsync(ct);

    public async Task<IReadOnlyList<SupplierCreditData>> GetSuppliersAsync(CancellationToken ct) =>
        await db.Suppliers.AsNoTracking().OrderBy(s => s.Id)
            .Select(s => new SupplierCreditData(s.Id, s.Name, s.LimitCents == null ? null : s.LimitCents / 100m, s.ReservedCents / 100m, s.UsedCents / 100m))
            .ToListAsync(ct);

    public async Task<SupplierCreditData?> GetSupplierAsync(string supplierId, CancellationToken ct) =>
        await db.Suppliers.AsNoTracking().Where(s => s.Id == supplierId)
            .Select(s => new SupplierCreditData(s.Id, s.Name, s.LimitCents == null ? null : s.LimitCents / 100m, s.ReservedCents / 100m, s.UsedCents / 100m))
            .SingleOrDefaultAsync(ct);

    public async Task<SupplierCreditData?> SetSupplierLimitAsync(
        string supplierId, decimal? limit, string actor, DateTimeOffset now, string correlationId, CancellationToken ct)
    {
        long? limitCents = limit is null ? null : decimal.ToInt64(limit.Value * 100m);
        await using var tx = await db.Database.BeginTransactionAsync(ct);

        // Escritura condicional: el límite nuevo no puede quedar por debajo de lo reservado y utilizado (RF-X1).
        var changed = await db.Suppliers
            .Where(s => s.Id == supplierId && (limitCents == null || s.ReservedCents + s.UsedCents <= limitCents))
            .ExecuteUpdateAsync(s => s.SetProperty(x => x.LimitCents, limitCents), ct);
        if (changed == 0)
        {
            await tx.RollbackAsync(ct);
            return await db.Suppliers.AsNoTracking().AnyAsync(s => s.Id == supplierId, ct)
                ? throw new ProntoPagoException(ErrorCode.ValidationError, "La solicitud tiene datos inválidos.",
                    [new FieldError("limit", "BELOW_COMMITTED", "El límite no puede ser menor que lo reservado más lo utilizado.")])
                : null;
        }

        db.AuditLog.Add(new AuditLogEntity
        {
            SupplierId = supplierId, Kind = "CREDIT_LIMIT_ASSIGNED", Actor = actor, OccurredAt = now.ToUnixTimeMilliseconds(),
            CreditScope = "SUPPLIER", Amount = limit,
            Note = limit is null ? "Límite del proveedor quitado" : "Límite del proveedor asignado", CorrelationId = correlationId,
        });
        await db.SaveChangesAsync(ct);
        db.ChangeTracker.Clear();
        await tx.CommitAsync(ct);
        return await db.Suppliers.AsNoTracking().Where(s => s.Id == supplierId)
            .Select(s => new SupplierCreditData(s.Id, s.Name, s.LimitCents == null ? null : s.LimitCents / 100m, s.ReservedCents / 100m, s.UsedCents / 100m))
            .SingleAsync(ct);
    }
}
