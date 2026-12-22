using ProntoPago.Application.Ports;
using ProntoPago.Domain;
using ProntoPago.Domain.Errors;

namespace ProntoPago.Application.Credit;

public sealed record CreditView(
    string View, decimal? PayerLimit, decimal? PayerAvailable, SupplierCreditView? Supplier,
    PayerCreditView? Payer, IReadOnlyList<SupplierCreditView>? Suppliers);
