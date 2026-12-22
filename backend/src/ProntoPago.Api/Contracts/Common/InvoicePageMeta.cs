namespace ProntoPago.Api.Contracts.Common;

/// <summary>Metadatos de la pagina de facturas (ADR-022): los de PageMeta mas la fecha valor vigente.</summary>
public sealed record InvoicePageMeta(string CorrelationId, int Page, int PageSize, int TotalItems, int TotalPages, string ValueDate)
    : ResponseMeta(CorrelationId);