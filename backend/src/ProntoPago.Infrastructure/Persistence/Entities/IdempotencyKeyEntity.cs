namespace ProntoPago.Infrastructure.Persistence.Entities;

// Filas de las tablas que BE-1 toca. Las tablas de negociación, outbox y tesorería llegan con BE-2/BE-3.
// Dinero: decimal en el modelo, centavos enteros en la base (ADR-001, conversor en AppDbContext).

/// <summary>Instantes en milisegundos UTC (ADR-001).</summary>
public sealed class IdempotencyKeyEntity
{
    public string CallerId { get; set; } = "";
    public string Key { get; set; } = "";
    public string RequestHash { get; set; } = "";
    public string Status { get; set; } = "";
    public int? ResponseStatus { get; set; }
    public string? ResponseBody { get; set; }
    public string CorrelationId { get; set; } = "";
    public long LockedUntil { get; set; }
    public long CreatedAt { get; set; }
    public long ExpiresAt { get; set; }
}
