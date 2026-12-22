namespace ProntoPago.Application.Ports;

/// <summary>Filtro de GET /invoices (ADR-022, ADR-024). El proveedor sale siempre del token; DisplayStatus es el estado visible y usa la fecha valor vigente.</summary>
public sealed record InvoiceFilter(string SupplierId, string? DisplayStatus, DateOnly ValueDate);
