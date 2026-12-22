using ProntoPago.Application.Ports;
using ProntoPago.Domain;
using ProntoPago.Domain.Errors;

namespace ProntoPago.Application.Credit;

public sealed record SupplierCreditView(string SupplierId, string Name, decimal? Limit, decimal Reserved, decimal Used, decimal? Available);
