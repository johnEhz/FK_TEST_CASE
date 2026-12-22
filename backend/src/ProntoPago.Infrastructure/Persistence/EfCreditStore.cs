using System.Globalization;
using Microsoft.EntityFrameworkCore;
using ProntoPago.Application.Ports;

namespace ProntoPago.Infrastructure.Persistence;

public sealed class EfCreditStore(AppDbContext db) : ICreditStore
{
    public async Task<PayerCreditData> GetPayerAsync(CancellationToken ct) =>
        await db.Payers.AsNoTracking().Select(p => new PayerCreditData(p.Id, p.Name, p.LimitCents / 100m, p.ReservedCents / 100m, p.UsedCents / 100m)).SingleAsync(ct);

    public async Task<IReadOnlyList<SupplierCreditData>> GetSuppliersAsync(CancellationToken ct) =>
        await db.Suppliers.AsNoTracking().OrderBy(s => s.Id)
            .Select(s => new SupplierCreditData(s.Id, s.Name, s.LimitCents == null ? null : s.LimitCents / 100m, s.ReservedCents / 100m, s.UsedCents / 100m)).ToListAsync(ct);
}
