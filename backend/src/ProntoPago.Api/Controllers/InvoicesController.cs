using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ProntoPago.Application.Invoices;
using ProntoPago.Domain;

namespace ProntoPago.Api.Controllers;

[ApiController]
[Route("api/v1/invoices")]
public sealed class InvoicesController(InvoiceQueryService invoices) : ControllerBase
{
    /// <summary>RF-01. La fecha valor viaja en meta.valueDate (ADR-020).</summary>
    [HttpGet]
    [Authorize(Roles = Roles.Supplier)]
    [ProducesResponseType<ApiResponse<IReadOnlyList<InvoiceDto>>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> List(CancellationToken ct) =>
        ApiResult.Invoices(InvoiceDtoMapper.ToDto(await invoices.ListAsync(User.RequiredSupplierId(), ct)));
}