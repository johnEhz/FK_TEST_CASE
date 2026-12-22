using ProntoPago.Application.Ports;
using ProntoPago.Domain;
using ProntoPago.Domain.Errors;

namespace ProntoPago.Application.Credit;

public sealed record PayerCreditView(string Id, string Name, decimal Limit, decimal Reserved, decimal Used, decimal Available);
