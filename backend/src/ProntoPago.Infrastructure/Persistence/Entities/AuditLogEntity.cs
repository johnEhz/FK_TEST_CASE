namespace ProntoPago.Infrastructure.Persistence.Entities;

/// <summary>Solo se inserta (RN-20). Los triggers de la base rechazan UPDATE y DELETE.</summary>
public sealed class AuditLogEntity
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
