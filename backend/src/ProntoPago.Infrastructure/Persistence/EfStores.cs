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

    private static async Task<IReadOnlyList<InvoiceData>> Query(IQueryable<InvoiceRow> q, CancellationToken ct) =>
        await q.AsNoTracking().OrderBy(i => i.Id)
            .Select(i => new InvoiceData(i.Id, i.Amount, i.DueDate, i.Status)).ToListAsync(ct);
}

public sealed class EfCreditStore(AppDbContext db) : ICreditStore
{
    public async Task<PayerCreditData> GetPayerAsync(CancellationToken ct) =>
        await db.Payers.AsNoTracking().Select(p => new PayerCreditData(p.Id, p.Name, p.Limit, p.Reserved, p.Used)).SingleAsync(ct);

    public async Task<IReadOnlyList<SupplierCreditData>> GetSuppliersAsync(CancellationToken ct) =>
        await db.Suppliers.AsNoTracking().OrderBy(s => s.Id)
            .Select(s => new SupplierCreditData(s.Id, s.Name, s.Limit, s.Reserved, s.Used)).ToListAsync(ct);
}

public sealed class EfNegotiationStore(AppDbContext db) : INegotiationStore
{
    public async Task CreateQuoteAsync(Quote q, string actor, string correlationId,
        Func<CancellationToken, Task> beforeCommit, CancellationToken ct)
    {
        var id = q.Id.ToString("D");
        db.Negotiations.Add(new NegotiationRow
        {
            Id = id,
            SupplierId = q.SupplierId,
            Status = "QUOTED",
            ValueDate = q.ValueDate,
            CreatedAt = q.CreatedAt.ToUnixTimeMilliseconds(),
            ExpiresAt = q.ExpiresAt.ToUnixTimeMilliseconds(),
            TotalAmount = q.Totals.Amount,
            TotalDiscount = q.Totals.Discount,
            TotalCommission = q.Totals.Commission,
            TotalNet = q.Totals.Net,
        });
        // EF no conoce la dependencia (sin navegaciones): se guarda primero la negociación, dentro de la misma transacción.
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        await db.SaveChangesAsync(ct);
        db.NegotiationItems.AddRange(q.Items.Select(i => new NegotiationItemRow
        {
            NegotiationId = id,
            InvoiceId = i.InvoiceId,
            Amount = i.Amount,
            TermDays = i.TermDays,
            AnnualRate = i.AnnualRate.ToString("0.0000", CultureInfo.InvariantCulture),
            Discount = i.Discount,
            Commission = i.Commission,
            Net = i.Net,
            IsActive = false, // simular nunca activa la factura (ADR-005)
        }));
        db.AuditLog.Add(new AuditLogRow
        {
            NegotiationId = id,
            SupplierId = q.SupplierId,
            Kind = "STATE_CHANGE",
            ToStatus = "QUOTED",
            Actor = actor,
            OccurredAt = q.CreatedAt.ToUnixTimeMilliseconds(),
            Note = "CotizaciÃ³n creada",
            CorrelationId = correlationId,
        });
        await db.SaveChangesAsync(ct);
        await beforeCommit(ct); // guarda la respuesta idempotente en esta misma transacción (ADR-006 punto 6)
        await tx.CommitAsync(ct);
    }
}



