namespace ProntoPago.Infrastructure.Persistence;

public sealed class NegotiationRow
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

public sealed class NegotiationItemRow
{
    public string NegotiationId { get; set; } = "";
    public string InvoiceId { get; set; } = "";
    public decimal Amount { get; set; }
    public int TermDays { get; set; }
    public string AnnualRate { get; set; } = "";
    public decimal Discount { get; set; }
    public decimal Commission { get; set; }
    public decimal Net { get; set; }
    public bool IsActive { get; set; }
}

/// <summary>Solo se inserta (RN-20). Los triggers de la base rechazan UPDATE y DELETE.</summary>
public sealed class AuditLogRow
{
    public long Id { get; set; }
    public string? NegotiationId { get; set; }
    public string? SupplierId { get; set; }
    public string Kind { get; set; } = "";
    public string? FromStatus { get; set; }
    public string? ToStatus { get; set; }
    public string Actor { get; set; } = "";
    public long OccurredAt { get; set; }
    public string? CreditScope { get; set; }
    public string? CreditMovement { get; set; }
    public decimal? Amount { get; set; }
    public int? Attempt { get; set; }
    public string? Outcome { get; set; }
    public string? Note { get; set; }
    public string CorrelationId { get; set; } = "";
}
