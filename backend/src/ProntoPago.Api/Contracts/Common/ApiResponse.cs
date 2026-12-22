namespace ProntoPago.Api.Contracts.Common;

/// <summary>Fabricas del sobre <see cref="ApiResponse{T}"/>.</summary>
public static class ApiResponse
{
    public static ApiResponse<T> Ok<T>(T data, string correlationId) => new(data, new ResponseMeta(correlationId));

    /// <summary>Pagina de facturas: la fecha valor viaja en meta.valueDate junto a los campos de pagina (ADR-022).</summary>
    public static PagedInvoices OkInvoices(InvoiceListDto list, string correlationId) => new(list.Page.Items,
        new InvoicePageMeta(correlationId, list.Page.Page, list.Page.PageSize, list.Page.TotalItems, list.Page.TotalPages, list.ValueDate));
}
