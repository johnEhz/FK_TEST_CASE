using ProntoPago.Api.Contracts.Common;
using ProntoPago.Application.Ports;

namespace ProntoPago.Api.Mappers;

public static class PagedResponseMapper
{
    public static PagedResponse<TDto> ToPaged<TSource, TDto>(PageView<TSource> page, Func<TSource, TDto> map) =>
        new(page.Items.Select(map).ToList(), page.Page, page.PageSize, page.TotalItems, page.TotalPages);
}
