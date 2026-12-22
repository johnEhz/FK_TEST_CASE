namespace ProntoPago.Api.Contracts.Common;

/// <summary>Página de resultados. Mismo JSON que el contrato: items, page, pageSize, totalItems, totalPages.</summary>
public sealed record PagedResponse<T>(IReadOnlyList<T> Items, int Page, int PageSize, int TotalItems, int TotalPages);
