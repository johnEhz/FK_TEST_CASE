namespace ProntoPago.Api.Contracts;

public sealed record SupplierCreditDto(string SupplierId, string Name, string? Limit, string Reserved, string Used, string? Available);
