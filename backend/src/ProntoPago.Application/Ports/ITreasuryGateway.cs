namespace ProntoPago.Application.Ports;

/// <summary>Puerto de tesorería (ADR-017). El adaptador deduplica por referencia (RN-15).</summary>
public interface ITreasuryGateway
{
    /// <exception cref="TreasuryTransientException">Error temporal, el pago no se ejecutó.</exception>
    /// <exception cref="TreasuryTimeoutException">Sin respuesta: el pago pudo ejecutarse.</exception>
    Task<PaymentResult> PayAsync(string reference, string negotiationId, string supplierId, decimal amount, CancellationToken ct);

    /// <summary>Estado real del pago por referencia (RN-17). Puede lanzar <see cref="TreasuryTimeoutException"/>.</summary>
    Task<PaymentStatus> GetPaymentAsync(string reference, CancellationToken ct);
}