using System.Globalization;
using Microsoft.EntityFrameworkCore;
using ProntoPago.Application.Ports;

namespace ProntoPago.Infrastructure.Persistence;

public sealed class EfCreditStore(AppDbContext db) : ICreditStore
{
    public async Task<PayerCreditData> GetPayerAsync(CancellationToken ct) =>
        await db.Payers.AsNoTracking().Select(p => new PayerCreditData(p.Id, p.Name, p.Limit, p.Reserved, p.Used)).SingleAsync(ct);

    public async Task<IReadOnlyList<SupplierCreditData>> GetSuppliersAsync(CancellationToken ct) =>
        await db.Suppliers.AsNoTracking().OrderBy(s => s.Id)
            .Select(s => new SupplierCreditData(s.Id, s.Name, s.Limit, s.Reserved, s.Used)).ToListAsync(ct);
}
