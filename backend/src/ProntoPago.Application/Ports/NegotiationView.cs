namespace ProntoPago.Application.Ports;

public sealed record NegotiationView(
    Guid Id, string Status, string SupplierId, DateOnly ValueDate, DateTimeOffset CreatedAt, DateTimeOffset ExpiresAt,
    DateTimeOffset? ConfirmedAt, IReadOnlyList<QuoteItem> Items, QuoteTotals Totals, string? PaymentReference,
    int DisbursementCycle, bool PaymentUnconfirmed, CreditImpact? CreditImpact = null);
