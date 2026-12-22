using System.Globalization;
using System.Text.RegularExpressions;
using ProntoPago.Application.Ports;
using ProntoPago.Domain;
using ProntoPago.Domain.Errors;

namespace ProntoPago.Application.Credit;

/// <summary>RF-07 / SUP-10 (b): el proveedor ve el pagador (límite y disponible) y lo propio; el operador ve todo. RF-X1: límite por proveedor.</summary>
public sealed partial class CreditService(ICreditStore store, IClock clock, ICorrelationContext correlation)
{
    [GeneratedRegex(@"^\d{1,16}\.\d{2}$")]
    private static partial Regex MoneyText();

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

    /// <summary>RF-X1. <paramref name="limitText"/> nulo quita el límite; si no, texto decimal con dos decimales (ADR-003).</summary>
    public async Task<SupplierCreditView> SetSupplierLimitAsync(
        string operatorId, string supplierId, string? limitText, CancellationToken ct)
    {
        decimal? limit = null;
        if (limitText is not null)
        {
            if (!MoneyText().IsMatch(limitText))
            {
                throw new ProntoPagoException(ErrorCode.ValidationError, "La solicitud tiene datos inválidos.",
                    [new FieldError("limit", "INVALID_FORMAT", "Use un monto con dos decimales, por ejemplo 20000.00.")]);
            }

            limit = decimal.Parse(limitText, CultureInfo.InvariantCulture);
        }

        var updated = await store.SetSupplierLimitAsync(supplierId, limit, $"OPERATOR:{operatorId}", clock.Now, correlation.Id, ct)
            ?? throw new ProntoPagoException(ErrorCode.NotFound, "Recurso no encontrado.");
        return Map(updated);
    }

    private static SupplierCreditView Map(SupplierCreditData s) =>
        new(s.Id, s.Name, s.Limit, s.Reserved, s.Used, s.Limit is null ? null : s.Limit - s.Reserved - s.Used);
}
