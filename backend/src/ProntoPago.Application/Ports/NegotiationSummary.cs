namespace ProntoPago.Application.Ports;

public sealed record NegotiationSummary(
    Guid Id, string Status, string SupplierId, DateOnly ValueDate, DateTimeOffset CreatedAt, DateTimeOffset ExpiresAt,
    int InvoiceCount, QuoteTotals Totals, bool PaymentUnconfirmed);
