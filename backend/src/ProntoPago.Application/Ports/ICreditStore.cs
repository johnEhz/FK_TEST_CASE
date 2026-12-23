namespace ProntoPago.Application.Ports;

public interface ICreditStore
{
    Task<PayerCreditData> GetPayerAsync(CancellationToken ct);

    Task<IReadOnlyList<SupplierCreditData>> GetSuppliersAsync(CancellationToken ct);

    /// <summary>Saldos de un proveedor (ADR-024). Nulo si no existe.</summary>
    Task<SupplierCreditData?> GetSupplierAsync(string supplierId, CancellationToken ct);

    /// <summary>
    /// RF-X1 / SUP-22: fija o quita el límite propio de un proveedor y audita el cambio en la misma transacción.
    /// Nulo si el proveedor no existe. Lanza VALIDATION_ERROR si el límite es menor que reservado + utilizado.
    /// </summary>
    Task<SupplierCreditData?> SetSupplierLimitAsync(
        string supplierId, decimal? limit, string actor, DateTimeOffset now, string correlationId, CancellationToken ct);
}
