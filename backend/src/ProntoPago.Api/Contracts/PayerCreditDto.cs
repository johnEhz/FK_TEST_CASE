namespace ProntoPago.Api.Contracts;

public sealed record PayerCreditDto(string? Id, string? Name, string Limit, string Reserved, string Used, string Available);
