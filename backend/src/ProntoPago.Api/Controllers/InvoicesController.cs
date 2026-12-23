using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ProntoPago.Application.Invoices;
using ProntoPago.Domain;

namespace ProntoPago.Api.Controllers;

[ApiController]
[Route("api/v1/invoices")]
public sealed class InvoicesController(InvoiceQueryService invoices, InvoiceSelectionService selection) : ControllerBase
{
    /// <summary>ADR-027 y ADR-028: resumen de la seleccion (total, plazos, elegibilidad, impacto en el cupo). POST de solo lectura: ids en el cuerpo, sin reserva ni Idempotency-Key.</summary>
    [HttpPost("selection-summary")]
    [Authorize(Roles = Roles.Supplier)]
    [ProducesResponseType<ApiResponse<InvoiceSelectionDto>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> SelectionSummary(InvoiceSelectionRequest request, CancellationToken ct)
    {
        Response.Headers.CacheControl = "no-store";
        return ApiResult.Ok(InvoiceSelectionDtoMapper.ToDto(
            await selection.SummarizeAsync(User.RequiredSupplierId(), request.InvoiceIds, ct)));
    }

    /// <summary>RF-01 y ADR-022: filtro por estado y elegibilidad, pagina ordenada. La fecha valor viaja en meta.valueDate.</summary>
    [HttpGet]
    [Authorize(Roles = Roles.Supplier)]
    [ProducesResponseType<PagedInvoices>(StatusCodes.Status200OK)]
    public async Task<IActionResult> List(
        [FromQuery] string? status, [FromQuery] string? eligible, [FromQuery] PaginationQuery paging, CancellationToken ct) =>
        ApiResult.Invoices(InvoiceDtoMapper.ToDto(
            await invoices.ListAsync(User.RequiredSupplierId(), status, eligible, paging.Page, paging.PageSize, ct)));
}