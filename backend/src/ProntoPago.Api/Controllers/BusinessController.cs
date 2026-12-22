using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ProntoPago.Api.Extensions;
using ProntoPago.Api.Responses;
using ProntoPago.Application.Credit;
using ProntoPago.Application.Invoices;
using ProntoPago.Application.Negotiations;
using ProntoPago.Application.Ports;
using ProntoPago.Domain;

namespace ProntoPago.Api.Controllers;

[ApiController]
[Route("api/v1")]
public sealed class BusinessController(
    InvoiceQueryService invoices, SimulateService simulate, CreditService credit, ApiResponder responder) : ControllerBase
{
    /// <summary>RF-01.</summary>
    [HttpGet("invoices")]
    [Authorize(Roles = Roles.Supplier)]
    [ProducesResponseType<InvoiceListDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> ListInvoices(CancellationToken ct) =>
        responder.Ok(InvoiceDtoMapper.ToDto(await invoices.ListAsync(User.RequiredSupplierId(), ct)));

    /// <summary>RF-02. Crea la cotización en QUOTED. No reserva cupo ni facturas.</summary>
    [HttpPost("negotiations/simulate")]
    [Authorize(Roles = Roles.Supplier)]
    [ProducesResponseType<NegotiationDto>(StatusCodes.Status201Created)]
    public Task<IActionResult> Simulate(SimulateRequest request, CancellationToken ct) =>
        responder.StoredAsync<Quote, NegotiationDto>(StatusCodes.Status201Created,
            render => simulate.SimulateAsync(User.RequiredSupplierId(), request.InvoiceIds!, HttpContext.CorrelationId(), render, ct),
            NegotiationDtoMapper.ToDto);

    /// <summary>RF-07. La forma depende del rol (SUP-10).</summary>
    [HttpGet("credit")]
    [Authorize(Roles = $"{Roles.Supplier},{Roles.Operator}")]
    [ProducesResponseType<CreditDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> GetCredit(CancellationToken ct) =>
        responder.Ok(CreditDtoMapper.ToDto(await credit.GetAsync(User.Role(), User.SupplierId(), ct)));
}