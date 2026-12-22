namespace ProntoPago.Application.Ports;

public sealed record SupplierCreditData(string Id, string Name, decimal? Limit, decimal Reserved, decimal Used);
