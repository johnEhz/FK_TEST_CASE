namespace ProntoPago.Application.Ports;

public interface ICreditStore
{
    Task<PayerCreditData> GetPayerAsync(CancellationToken ct);

    Task<IReadOnlyList<SupplierCreditData>> GetSuppliersAsync(CancellationToken ct);
}
