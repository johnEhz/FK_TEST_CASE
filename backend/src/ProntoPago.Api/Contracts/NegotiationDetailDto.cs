namespace ProntoPago.Api.Contracts;

public sealed record NegotiationDetailDto(
    string Id, string Status, string SupplierId, string ValueDate, DateTimeOffset CreatedAt, DateTimeOffset ExpiresAt,
    DateTimeOffset? ConfirmedAt, IReadOnlyList<NegotiationItemDto> Items, TotalsDto Totals, string? PaymentReference,
    int DisbursementCycle, bool PaymentUnconfirmed, CreditImpactDto? CreditImpact,
    IReadOnlyList<TimelineEventDto> Timeline);
