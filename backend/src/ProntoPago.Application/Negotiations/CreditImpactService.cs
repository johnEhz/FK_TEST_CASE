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
        var payerProjection = new CreditProjectionData(null, payerAvailable, payerAvailable - toReserve);

        CreditProjectionData? supplierProjection = null;
        if (supplier?.Limit is { } limit)
        {
            var available = limit - supplier.Reserved - supplier.Used;
            supplierProjection = new CreditProjectionData(limit, available, available - toReserve);
        }

        var sufficient = payerProjection.AvailableAfter >= 0 && (supplierProjection is null || supplierProjection.AvailableAfter >= 0);
        return new CreditImpact(clock.Now, toReserve, payerProjection, supplierProjection, sufficient);
    }
}