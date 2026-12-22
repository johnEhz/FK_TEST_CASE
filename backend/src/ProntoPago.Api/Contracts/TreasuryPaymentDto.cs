namespace ProntoPago.Api.Contracts;

public sealed record TreasuryPaymentDto(string Reference, string NegotiationId, string SupplierId, string Amount, DateTimeOffset ExecutedAt);
