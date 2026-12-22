using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ProntoPago.Application.Invoices;
using ProntoPago.Domain;

namespace ProntoPago.Api.Controllers;

[ApiController]
[Route("api/v1/invoices")]
public sealed class InvoicesController(InvoiceQueryService invoices) : ControllerBase
{
    /// <summary>RF-01 y ADR-022: filtro por estado y elegibilidad, pagina ordenada. La fecha valor viaja en meta.valueDate.</summary>
    [HttpGet]
    [Authorize(Roles = Roles.Supplier)]
    [ProducesResponseType<PagedInvoices>(StatusCodes.Status200OK)]
    public async Task<IActionResult> List(
        [FromQuery] string? status, [FromQuery] string? eligible, [FromQuery] PaginationQuery paging, CancellationToken ct) =>
        ApiResult.Invoices(InvoiceDtoMapper.ToDto(
            await invoices.ListAsync(User.RequiredSupplierId(), status, eligible, paging.Page, paging.PageSize, ct)));
}