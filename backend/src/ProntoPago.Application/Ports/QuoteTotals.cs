namespace ProntoPago.Application.Ports;

public sealed record QuoteTotals(decimal Amount, decimal Discount, decimal Commission, decimal Net);
