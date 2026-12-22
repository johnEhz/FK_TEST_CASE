namespace ProntoPago.Api.Contracts.Common;

/// <summary>Parámetros ?page y ?pageSize. Los límites (page >= 1, pageSize 1..100) los valida el caso de uso con el error OUT_OF_RANGE del contrato.</summary>
public sealed class PaginationQuery
{
    public int Page { get; init; } = 1;

    public int PageSize { get; init; } = 20;
}
