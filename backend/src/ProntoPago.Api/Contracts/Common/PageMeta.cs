namespace ProntoPago.Api.Contracts.Common;

/// <summary>Metadatos de una lista paginada (ADR-020).</summary>
public sealed record PageMeta(string CorrelationId, int Page, int PageSize, int TotalItems, int TotalPages) : ResponseMeta(CorrelationId);