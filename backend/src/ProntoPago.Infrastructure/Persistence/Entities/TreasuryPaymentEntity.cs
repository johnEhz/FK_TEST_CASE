namespace ProntoPago.Infrastructure.Persistence.Entities;

/// <summary>Registro de pagos realmente ejecutados por la tesorería simulada. Una fila por referencia (RN-15).</summary>
public sealed class TreasuryPaymentEntity
{
    public string Reference { get; set; } = "";
    public string NegotiationId { get; set; } = "";
    public string SupplierId { get; set; } = "";
    public decimal Amount { get; set; }
    public long ExecutedAt { get; set; }
}