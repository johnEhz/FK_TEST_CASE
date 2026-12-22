namespace ProntoPago.Api.Contracts.Common;

/// <summary>Metadatos de la lista de facturas: agrega la fecha valor vigente (ADR-020 regla 3).</summary>
public sealed record InvoiceListMeta(string CorrelationId, string ValueDate) : ResponseMeta(CorrelationId);