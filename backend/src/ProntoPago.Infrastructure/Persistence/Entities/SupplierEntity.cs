namespace ProntoPago.Infrastructure.Persistence.Entities;

// Filas de las tablas que BE-1 toca. Las tablas de negociación, outbox y tesorería llegan con BE-2/BE-3.

public sealed class SupplierEntity
{
    public string Id { get; set; } = "";
    public string PayerId { get; set; } = "";
    public string Name { get; set; } = "";
    /// <summary>Centavos enteros; nulo si no hay límite propio.</summary>
    public long? LimitCents { get; set; }
    public long ReservedCents { get; set; }
    public long UsedCents { get; set; }
}
