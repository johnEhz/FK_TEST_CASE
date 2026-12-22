namespace ProntoPago.Api.Contracts.Common;

/// <summary>Sobre de una lista paginada: { data: [...], meta: { correlationId, page, pageSize, totalItems, totalPages } }.</summary>
public sealed record PagedResponse<T>(IReadOnlyList<T> Data, PageMeta Meta);