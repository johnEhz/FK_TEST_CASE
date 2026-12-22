namespace ProntoPago.Infrastructure.Persistence.Entities;

/// <summary>Mensaje del outbox (ADR-007). Instantes en milisegundos UTC.</summary>
public sealed class OutboxMessageEntity
{
    public long Id { get; set; }
    public string MessageId { get; set; } = "";
    public string Type { get; set; } = "";
    public string NegotiationId { get; set; } = "";
    public int Cycle { get; set; }
    public int Attempt { get; set; }
    public string Status { get; set; } = "";
    public long AvailableAt { get; set; }
    public string? LeaseOwner { get; set; }
    public long? LeaseUntil { get; set; }
    public string CorrelationId { get; set; } = "";
    public long CreatedAt { get; set; }
}