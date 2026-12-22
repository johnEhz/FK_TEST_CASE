namespace ProntoPago.Application.Ports;

public sealed record PayerCreditData(string Id, string Name, decimal Limit, decimal Reserved, decimal Used);
