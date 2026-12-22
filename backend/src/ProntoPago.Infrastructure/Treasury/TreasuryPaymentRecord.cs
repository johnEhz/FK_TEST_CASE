namespace ProntoPago.Infrastructure.Treasury;

public sealed record TreasuryPaymentRecord(string Reference, string NegotiationId, string SupplierId, decimal Amount, DateTimeOffset ExecutedAt);