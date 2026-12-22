using ProntoPago.Infrastructure.Persistence.Entities;
using Microsoft.EntityFrameworkCore;
using ProntoPago.Application.Ports;
using ProntoPago.Domain.Invoices;

namespace ProntoPago.Infrastructure.Persistence;

public sealed class EfInvoiceStore(AppDbContext db) : IInvoiceStore
{
    /// <summary>
    /// El proveedor del token filtra primero. El filtro por estado visible (ADR-024) es el mismo predicado que
    /// <see cref="InvoiceDisplay.Compute"/>, escrito en LINQ con los limites de BusinessLimits: plazo 10..120 es vencimiento entre
    /// valueDate + 10 y + 120 dias. Eligibility.Evaluate sigue dando los motivos.
    /// </summary>
    public async Task<PageView<InvoiceData>> PageAsync(InvoiceFilter filter, int page, int pageSize, CancellationToken ct)
    {
        var valueDate = filter.ValueDate;
        var minDue = valueDate.AddDays(BusinessLimits.MinTermDays);
        var maxDue = valueDate.AddDays(BusinessLimits.MaxTermDays);
        var query = db.Invoices.AsNoTracking().Where(i => i.SupplierId == filter.SupplierId);
        query = filter.DisplayStatus switch
        {
            null => query,
            InvoiceDisplayStatuses.Negotiated => query.Where(i => i.Status == InvoiceStatuses.Negotiated),
            InvoiceDisplayStatuses.Reserved => query.Where(i => i.Status == InvoiceStatuses.Reserved),
            InvoiceDisplayStatuses.Blocked => query.Where(i => i.Status == InvoiceStatuses.Blocked),
            InvoiceDisplayStatuses.PastDue => query.Where(i => i.Status == InvoiceStatuses.Available && i.DueDate < valueDate),
            InvoiceDisplayStatuses.Eligible => query.Where(i => i.Status == InvoiceStatuses.Available
                && i.DueDate >= minDue && i.DueDate <= maxDue && i.Amount >= BusinessLimits.MinAmount),
            InvoiceDisplayStatuses.NotEligible => query.Where(i => i.Status == InvoiceStatuses.Available && i.DueDate >= valueDate
                && !(i.DueDate >= minDue && i.DueDate <= maxDue && i.Amount >= BusinessLimits.MinAmount)),
            _ => throw new ArgumentOutOfRangeException(nameof(filter), filter.DisplayStatus, "Estado visible desconocido."),
        };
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