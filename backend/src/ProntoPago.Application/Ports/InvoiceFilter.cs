namespace ProntoPago.Application.Ports;

/// <summary>Filtro de GET /invoices (ADR-022). El proveedor sale siempre del token; Eligible usa la fecha valor vigente (RN-08).</summary>
public sealed record InvoiceFilter(string SupplierId, string? Status, bool? Eligible, DateOnly ValueDate);