using System.Globalization;
using ProntoPago.Application.Ports;
using ProntoPago.Infrastructure.Persistence.Entities;

namespace ProntoPago.Infrastructure.Persistence.Mappers;

/// <summary>Entidades de persistencia a las vistas de la capa de aplicación. Sin acceso a datos ni lógica de negocio.</summary>
public static class NegotiationEntityMapper
{
    public static NegotiationView ToView(NegotiationEntity n, IEnumerable<NegotiationItemEntity> items, TimeSpan offset) => new(
        Guid.Parse(n.Id), n.Status, n.SupplierId, n.ValueDate,
        DateTimeOffset.FromUnixTimeMilliseconds(n.CreatedAt).ToOffset(offset),
        DateTimeOffset.FromUnixTimeMilliseconds(n.ExpiresAt).ToOffset(offset),
        n.ConfirmedAt is null ? null : DateTimeOffset.FromUnixTimeMilliseconds(n.ConfirmedAt.Value).ToOffset(offset),
        items.OrderBy(i => i.InvoiceId, StringComparer.Ordinal).Select(ToItem).ToList(),
        new QuoteTotals(n.TotalAmount, n.TotalDiscount, n.TotalCommission, n.TotalNet),
        n.PaymentReference, n.DisbursementCycle, n.PaymentUnconfirmed);

    public static NegotiationSummary ToSummary(NegotiationEntity n, int invoiceCount, TimeSpan offset) => new(
        Guid.Parse(n.Id), n.Status, n.SupplierId, n.ValueDate,
        DateTimeOffset.FromUnixTimeMilliseconds(n.CreatedAt).ToOffset(offset),
        DateTimeOffset.FromUnixTimeMilliseconds(n.ExpiresAt).ToOffset(offset), invoiceCount,
        new QuoteTotals(n.TotalAmount, n.TotalDiscount, n.TotalCommission, n.TotalNet), n.PaymentUnconfirmed);

    public static TimelineEvent ToTimelineEvent(AuditLogEntity a, int sequence, TimeSpan offset) => new(
        sequence, DateTimeOffset.FromUnixTimeMilliseconds(a.OccurredAt).ToOffset(offset), a.Kind, a.FromStatus, a.ToStatus,
        a.Actor, a.CorrelationId, a.Note ?? string.Empty, a.CreditScope, a.CreditMovement, a.Amount, a.Attempt, a.Outcome);

    private static QuoteItem ToItem(NegotiationItemEntity i) => new(
        i.InvoiceId, i.Amount, i.TermDays, decimal.Parse(i.AnnualRate, CultureInfo.InvariantCulture), i.Discount, i.Commission, i.Net);
}
