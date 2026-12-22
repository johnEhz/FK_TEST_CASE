using ProntoPago.Infrastructure.Persistence.Entities;
using System.Globalization;
using Microsoft.EntityFrameworkCore;
using ProntoPago.Application.Ports;

namespace ProntoPago.Infrastructure.Persistence;

public sealed class EfNegotiationStore(AppDbContext db) : INegotiationStore
{
    public async Task CreateQuoteAsync(Quote q, string actor, string correlationId,
        Func<CancellationToken, Task> beforeCommit, CancellationToken ct)
    {
        var id = q.Id.ToString("D");
        db.Negotiations.Add(new NegotiationEntity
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
        db.NegotiationItems.AddRange(q.Items.Select(i => new NegotiationItemEntity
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
        db.AuditLog.Add(new AuditLogEntity
        {
            NegotiationId = id,
            SupplierId = q.SupplierId,
            Kind = "STATE_CHANGE",
            ToStatus = "QUOTED",
            Actor = actor,
            OccurredAt = q.CreatedAt.ToUnixTimeMilliseconds(),
            Note = "Cotización creada",
            CorrelationId = correlationId,
        });
        await db.SaveChangesAsync(ct);
        await beforeCommit(ct); // guarda la respuesta idempotente en esta misma transacción (ADR-006 punto 6)
        await tx.CommitAsync(ct);
    }
}
