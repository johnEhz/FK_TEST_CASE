namespace ProntoPago.Api.Contracts;

public sealed record NegotiationSummaryDto(
    string Id, string Status, string SupplierId, string ValueDate, DateTimeOffset CreatedAt, DateTimeOffset ExpiresAt,
    int InvoiceCount, TotalsDto Totals, bool PaymentUnconfirmed);
