namespace ProntoPago.Infrastructure.Persistence.Entities;

// Filas de las tablas que BE-1 toca. Las tablas de negociación, outbox y tesorería llegan con BE-2/BE-3.

public sealed class PayerEntity
{
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
    /// <summary>Centavos enteros: la aritmética de cupo se traduce a SQL sin conversores (ADR-019).</summary>
    public long LimitCents { get; set; }
    public long ReservedCents { get; set; }
    public long UsedCents { get; set; }
}
