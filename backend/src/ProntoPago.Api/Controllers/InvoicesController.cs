using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ProntoPago.Api.Extensions;
using ProntoPago.Api.Responses;
using ProntoPago.Application.Invoices;
using ProntoPago.Domain;

namespace ProntoPago.Api.Controllers;

[ApiController]
[Route("api/v1/invoices")]
public sealed class InvoicesController(InvoiceQueryService invoices, ApiResponder responder) : ControllerBase
{
    /// <summary>RF-01.</summary>
    [HttpGet]
    [Authorize(Roles = Roles.Supplier)]
    [ProducesResponseType<InvoiceListDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> List(CancellationToken ct) =>
        responder.Ok(InvoiceDtoMapper.ToDto(await invoices.ListAsync(User.RequiredSupplierId(), ct)));
}
