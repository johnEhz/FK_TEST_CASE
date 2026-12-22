namespace ProntoPago.Infrastructure.Persistence;

// Filas de las tablas que BE-1 toca. Las tablas de negociación, outbox y tesorería llegan con BE-2/BE-3.
// Dinero: decimal en el modelo, centavos enteros en la base (ADR-001, conversor en AppDbContext).

public sealed class PayerRow
{
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
    public decimal Limit { get; set; }
    public decimal Reserved { get; set; }
    public decimal Used { get; set; }
}

public sealed class SupplierRow
{
    public string Id { get; set; } = "";
    public string PayerId { get; set; } = "";
    public string Name { get; set; } = "";
    public decimal? Limit { get; set; }
    public decimal Reserved { get; set; }
    public decimal Used { get; set; }
}

public sealed class UserRow
{
    public string Id { get; set; } = "";
    public string Email { get; set; } = "";
    public string PasswordHash { get; set; } = "";
    public string Role { get; set; } = "";
    public string? SupplierId { get; set; }
}

public sealed class InvoiceRow
{
    public string Id { get; set; } = "";
    public string SupplierId { get; set; } = "";
    public decimal Amount { get; set; }
    public DateOnly DueDate { get; set; }
    public string Status { get; set; } = "";
    public string? NegotiationId { get; set; }
}

/// <summary>Instantes en milisegundos UTC (ADR-001).</summary>
public sealed class IdempotencyKeyRow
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
