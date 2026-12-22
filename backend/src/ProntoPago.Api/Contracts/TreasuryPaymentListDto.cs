namespace ProntoPago.Api.Contracts;

public sealed record TreasuryPaymentListDto(IReadOnlyList<TreasuryPaymentDto> Items);
