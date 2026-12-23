namespace ProntoPago.Api.Contracts;

public sealed record CreditImpactDto(
    DateTimeOffset AsOf, string ToReserve, CreditProjectionDto Payer, CreditProjectionDto? Supplier, bool Sufficient, string Shortfall);