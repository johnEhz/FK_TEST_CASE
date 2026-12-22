namespace ProntoPago.Infrastructure.Persistence.Entities;

// Filas de las tablas que BE-1 toca. Las tablas de negociación, outbox y tesorería llegan con BE-2/BE-3.
// Dinero: decimal en el modelo, centavos enteros en la base (ADR-001, conversor en AppDbContext).

public sealed class InvoiceEntity
{
    public string Id { get; set; } = "";
    public string SupplierId { get; set; } = "";
    public decimal Amount { get; set; }
    public DateOnly DueDate { get; set; }
    public string Status { get; set; } = "";
    public string? NegotiationId { get; set; }
}
