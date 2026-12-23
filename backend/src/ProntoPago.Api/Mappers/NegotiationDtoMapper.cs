using ProntoPago.Application.Ports;

namespace ProntoPago.Api.Mappers;

/// <summary>Vistas de la capa de aplicación a los DTO del contrato. El frontend no calcula dinero: todo sale ya formateado (ADR-003).</summary>
public static class NegotiationDtoMapper
{
    public static NegotiationDto ToDto(NegotiationView n) => new(
        n.Id.ToString("D"), n.Status, n.SupplierId, Fmt.Date(n.ValueDate), n.CreatedAt, n.ExpiresAt, n.ConfirmedAt,
        n.Items.Select(ToItem).ToList(), ToTotals(n.Totals), n.PaymentReference, n.DisbursementCycle, n.PaymentUnconfirmed, ToImpact(n.CreditImpact));

    public static NegotiationDto ToDto(Quote q) => new(
        q.Id.ToString("D"), "QUOTED", q.SupplierId, Fmt.Date(q.ValueDate), q.CreatedAt, q.ExpiresAt, null,
        q.Items.Select(ToItem).ToList(), ToTotals(q.Totals), null, 0, false, ToImpact(q.CreditImpact));

    public static NegotiationDetailDto ToDetail(NegotiationDetailView d)
    {
        var n = d.Negotiation;
        return new NegotiationDetailDto(n.Id.ToString("D"), n.Status, n.SupplierId, Fmt.Date(n.ValueDate), n.CreatedAt, n.ExpiresAt,
            n.ConfirmedAt, n.Items.Select(ToItem).ToList(), ToTotals(n.Totals), n.PaymentReference, n.DisbursementCycle,
            n.PaymentUnconfirmed, ToImpact(n.CreditImpact), d.Timeline.Select(ToEvent).ToList());
    }

    public static PageView<NegotiationSummaryDto> ToPage(PageView<NegotiationSummary> p) =>
        new(p.Items.Select(ToSummary).ToList(), p.Page, p.PageSize, p.TotalItems, p.TotalPages);

    private static NegotiationSummaryDto ToSummary(NegotiationSummary n) => new(n.Id.ToString("D"), n.Status, n.SupplierId,
        Fmt.Date(n.ValueDate), n.CreatedAt, n.ExpiresAt, n.InvoiceCount, ToTotals(n.Totals), n.PaymentUnconfirmed);

    public static CreditImpactDto? ToImpact(CreditImpact? c) => c is null ? null : new(
        c.AsOf, Fmt.Money(c.ToReserve), ToProjection(c.Payer), c.Supplier is null ? null : ToProjection(c.Supplier), c.Sufficient, Fmt.Money(c.Shortfall));

    private static CreditProjectionDto ToProjection(CreditProjectionData p) =>
        new(p.Limit is null ? null : Fmt.Money(p.Limit.Value), Fmt.Money(p.AvailableBefore), Fmt.Money(p.AvailableAfter), Fmt.Money(p.Shortfall));

    private static TimelineEventDto ToEvent(TimelineEvent e) => new(
        e.Sequence, e.OccurredAt, e.Type, e.FromStatus, e.ToStatus, e.Actor, e.CorrelationId, e.Note, e.CreditScope,
        e.CreditMovement, e.Amount is null ? null : Fmt.Money(e.Amount.Value), e.Attempt, e.Outcome);

    private static NegotiationItemDto ToItem(QuoteItem i) => new(
        i.InvoiceId, Fmt.Money(i.Amount), i.TermDays, Fmt.Rate(i.AnnualRate), Fmt.Money(i.Discount), Fmt.Money(i.Commission), Fmt.Money(i.Net));

    private static TotalsDto ToTotals(QuoteTotals t) =>
        new(Fmt.Money(t.Amount), Fmt.Money(t.Discount), Fmt.Money(t.Commission), Fmt.Money(t.Net));
}