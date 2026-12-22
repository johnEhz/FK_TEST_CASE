namespace ProntoPago.Infrastructure.Persistence.Entities;

public sealed class NegotiationEntity
{
    public string Id { get; set; } = "";
    public string SupplierId { get; set; } = "";
    public string Status { get; set; } = "";
    public int Version { get; set; }
    public DateOnly ValueDate { get; set; }
    public long CreatedAt { get; set; }
    public long ExpiresAt { get; set; }
    public long? ConfirmedAt { get; set; }
    public decimal TotalAmount { get; set; }
    public decimal TotalDiscount { get; set; }
    public decimal TotalCommission { get; set; }
    public decimal TotalNet { get; set; }
    public string? PaymentReference { get; set; }
    public int DisbursementCycle { get; set; }
    public bool PaymentUnconfirmed { get; set; }
}
