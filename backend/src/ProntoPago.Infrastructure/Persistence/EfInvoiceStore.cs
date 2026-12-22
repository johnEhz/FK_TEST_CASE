using ProntoPago.Infrastructure.Persistence.Entities;
using Microsoft.EntityFrameworkCore;
using ProntoPago.Application.Ports;
using ProntoPago.Domain.Invoices;

namespace ProntoPago.Infrastructure.Persistence;

public sealed class EfInvoiceStore(AppDbContext db) : IInvoiceStore
{
    /// <summary>
    /// El proveedor del token filtra primero. "Elegible" (RN-08) se expresa en LINQ con los limites de BusinessLimits: AVAILABLE,
    /// vencimiento entre valueDate + 10 y + 120 dias (plazo 10..120) y valor >= 100,00. Eligibility.Evaluate sigue dando los motivos.
    /// </summary>
    public async Task<PageView<InvoiceData>> PageAsync(InvoiceFilter filter, int page, int pageSize, CancellationToken ct)
    {
        var minDue = filter.ValueDate.AddDays(BusinessLimits.MinTermDays);
        var maxDue = filter.ValueDate.AddDays(BusinessLimits.MaxTermDays);
        var query = db.Invoices.AsNoTracking().Where(i => i.SupplierId == filter.SupplierId);
        if (filter.Status is not null)
        {
            query = query.Where(i => i.Status == filter.Status);
        }

        if (filter.Eligible is true)
        {
            query = query.Where(i => i.Status == InvoiceStatuses.Available && i.DueDate >= minDue && i.DueDate <= maxDue
                && i.Amount >= BusinessLimits.MinAmount);
        }
        else if (filter.Eligible is false)
        {
            query = query.Where(i => !(i.Status == InvoiceStatuses.Available && i.DueDate >= minDue && i.DueDate <= maxDue
                && i.Amount >= BusinessLimits.MinAmount));
        }

        var total = await query.CountAsync(ct);
        var rows = await query.OrderBy(i => i.DueDate).ThenBy(i => i.Id)
            .Skip((page - 1) * pageSize).Take(pageSize)
            .Select(i => new InvoiceData(i.Id, i.Amount, i.DueDate, i.Status)).ToListAsync(ct);
        return new PageView<InvoiceData>(rows, page, pageSize, total, (total + pageSize - 1) / pageSize);
    }

    public async Task<IReadOnlyList<InvoiceData>> FindBySupplierAsync(
        string supplierId, IReadOnlyCollection<string> ids, CancellationToken ct) =>
        await db.Invoices.AsNoTracking().Where(i => i.SupplierId == supplierId && ids.Contains(i.Id)).OrderBy(i => i.Id)
            .Select(i => new InvoiceData(i.Id, i.Amount, i.DueDate, i.Status)).ToListAsync(ct);
}