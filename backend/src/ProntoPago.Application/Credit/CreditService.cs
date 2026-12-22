using ProntoPago.Application.Ports;
using ProntoPago.Domain;
using ProntoPago.Domain.Errors;

namespace ProntoPago.Application.Credit;

public sealed record PayerCreditView(string Id, string Name, decimal Limit, decimal Reserved, decimal Used, decimal Available);

public sealed record SupplierCreditView(string SupplierId, string Name, decimal? Limit, decimal Reserved, decimal Used, decimal? Available);

public sealed record CreditView(
    string View, decimal? PayerLimit, decimal? PayerAvailable, SupplierCreditView? Supplier,
    PayerCreditView? Payer, IReadOnlyList<SupplierCreditView>? Suppliers);

/// <summary>RF-07 / SUP-10 (b): el proveedor ve el pagador (límite y disponible) y lo propio; el operador ve todo.</summary>
public sealed class CreditService(ICreditStore store)
{
    public async Task<CreditView> GetAsync(string role, string? supplierId, CancellationToken ct)
    {
        var payer = await store.GetPayerAsync(ct);
        var suppliers = (await store.GetSuppliersAsync(ct)).Select(Map).ToList();
        var payerView = new PayerCreditView(payer.Id, payer.Name, payer.Limit, payer.Reserved, payer.Used,
            payer.Limit - payer.Reserved - payer.Used);

        if (role == Roles.Operator)
        {
            return new CreditView(Roles.Operator, null, null, null, payerView, suppliers);
        }

        var own = suppliers.FirstOrDefault(s => s.SupplierId == supplierId)
            ?? throw new ProntoPagoException(ErrorCode.NotFound, "Recurso no encontrado.");
        return new CreditView(Roles.Supplier, payerView.Limit, payerView.Available, own, null, null);
    }

    private static SupplierCreditView Map(SupplierCreditData s) =>
        new(s.Id, s.Name, s.Limit, s.Reserved, s.Used, s.Limit is null ? null : s.Limit - s.Reserved - s.Used);
}
