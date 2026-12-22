namespace ProntoPago.Api.Contracts.Common;

/// <summary>Fábricas del sobre <see cref="ApiResponse{T}"/>.</summary>
public static class ApiResponse
{
    public static ApiResponse<T> Ok<T>(T data, string correlationId) => new(data, new ResponseMeta(correlationId));

    /// <summary>Lista de facturas sin paginar: la fecha valor viaja en meta.valueDate.</summary>
    public static ApiResponse<IReadOnlyList<T>> OkList<T>(IReadOnlyList<T> items, string valueDate, string correlationId) =>
        new(items, new InvoiceListMeta(correlationId, valueDate));
}