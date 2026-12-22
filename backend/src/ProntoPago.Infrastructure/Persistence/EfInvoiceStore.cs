using ProntoPago.Infrastructure.Persistence.Entities;
using System.Globalization;
using Microsoft.EntityFrameworkCore;
using ProntoPago.Application.Ports;

namespace ProntoPago.Infrastructure.Persistence;

public sealed class EfInvoiceStore(AppDbContext db) : IInvoiceStore
{
    public async Task<IReadOnlyList<InvoiceData>> ListBySupplierAsync(string supplierId, CancellationToken ct) =>
        await Query(db.Invoices.Where(i => i.SupplierId == supplierId), ct);

    public async Task<IReadOnlyList<InvoiceData>> FindBySupplierAsync(
        string supplierId, IReadOnlyCollection<string> ids, CancellationToken ct) =>
        await Query(db.Invoices.Where(i => i.SupplierId == supplierId && ids.Contains(i.Id)), ct);

    private static async Task<IReadOnlyList<InvoiceData>> Query(IQueryable<InvoiceEntity> q, CancellationToken ct) =>
        await q.AsNoTracking().OrderBy(i => i.Id)
            .Select(i => new InvoiceData(i.Id, i.Amount, i.DueDate, i.Status)).ToListAsync(ct);
}
