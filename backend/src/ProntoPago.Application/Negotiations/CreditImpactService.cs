using ProntoPago.Application.Ports;

namespace ProntoPago.Application.Negotiations;

/// <summary>ADR-024: calcula en el servidor, desde los saldos de la base, cuanto cupo consumiria una cotizacion.</summary>
public sealed class CreditImpactService(ICreditStore credit, IClock clock)
{
    /// <param name="toReserve">Suma del valor de las facturas (RN-12), no del neto.</param>
    public async Task<CreditImpact> ForAsync(string supplierId, decimal toReserve, CancellationToken ct)
    {
        var payer = await credit.GetPayerAsync(ct);
        var supplier = await credit.GetSupplierAsync(supplierId, ct);

        var payerAvailable = payer.Limit - payer.Reserved - payer.Used;
        var payerProjection = Project(null, payerAvailable, toReserve);

        CreditProjectionData? supplierProjection = null;
        if (supplier?.Limit is { } limit)
        {
            var available = limit - supplier.Reserved - supplier.Used;
            supplierProjection = Project(limit, available, toReserve);
        }

        var shortfall = Math.Max(payerProjection.Shortfall, supplierProjection?.Shortfall ?? 0m);
        return new CreditImpact(clock.Now, toReserve, payerProjection, supplierProjection, shortfall == 0m, shortfall);
    }

    /// <summary>ADR-028: availableAfter nunca es negativo; shortfall dice cuanto falta.</summary>
    private static CreditProjectionData Project(decimal? limit, decimal availableBefore, decimal toReserve) =>
        new(limit, availableBefore, Math.Max(0m, availableBefore - toReserve), Math.Max(0m, toReserve - availableBefore));
}