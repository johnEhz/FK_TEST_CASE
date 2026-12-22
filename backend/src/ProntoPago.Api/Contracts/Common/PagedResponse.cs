using ProntoPago.Application.Ports;

namespace ProntoPago.Api.Contracts.Common;

/// <summary>Fábrica del sobre <see cref="PagedResponse{T}"/>.</summary>
public static class PagedResponse
{
    public static PagedResponse<T> From<T>(PageView<T> page, string correlationId) =>
        new(page.Items, new PageMeta(correlationId, page.Page, page.PageSize, page.TotalItems, page.TotalPages));
}