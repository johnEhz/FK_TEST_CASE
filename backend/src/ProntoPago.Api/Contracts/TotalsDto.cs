namespace ProntoPago.Api.Contracts;

public sealed record TotalsDto(string Amount, string Discount, string Commission, string Net);
