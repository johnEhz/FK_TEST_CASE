using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ProntoPago.Api.Extensions;
using ProntoPago.Api.Responses;
using ProntoPago.Application.Negotiations;
using ProntoPago.Application.Ports;
using ProntoPago.Domain;

namespace ProntoPago.Api.Controllers;

[ApiController]
[Route("api/v1/negotiations")]
public sealed class NegotiationsController(
    NegotiationService negotiations, SimulateService simulate, ApiResponder responder) : ControllerBase
{
    /// <summary>RF-02. Crea la cotización en QUOTED. No reserva cupo ni facturas.</summary>
    [HttpPost("simulate")]
    [Authorize(Roles = Roles.Supplier)]
    [ProducesResponseType<NegotiationDto>(StatusCodes.Status201Created)]
    public Task<IActionResult> Simulate(SimulateRequest request, CancellationToken ct) =>
        responder.StoredAsync<Quote, NegotiationDto>(StatusCodes.Status201Created,
            render => simulate.SimulateAsync(User.RequiredSupplierId(), request.InvoiceIds!, HttpContext.CorrelationId(), render, ct),
            NegotiationDtoMapper.ToDto);

    /// <summary>RF-03. Responde sin esperar el desembolso.</summary>
    [HttpPost("{negotiationId}/confirm")]
    [Authorize(Roles = Roles.Supplier)]
    [ProducesResponseType<NegotiationDto>(StatusCodes.Status200OK)]
    public Task<IActionResult> Confirm(string negotiationId, CancellationToken ct) =>
        responder.StoredAsync<NegotiationView, NegotiationDto>(StatusCodes.Status200OK,
            render => negotiations.ConfirmAsync(User.RequiredSupplierId(), negotiationId, HttpContext.CorrelationId(), render, ct),
            NegotiationDtoMapper.ToDto);

    /// <summary>RF-06.</summary>
    [HttpPost("{negotiationId}/cancel")]
    [Authorize(Roles = Roles.Supplier)]
    [ProducesResponseType<NegotiationDto>(StatusCodes.Status200OK)]
    public Task<IActionResult> Cancel(string negotiationId, CancellationToken ct) =>
        responder.StoredAsync<NegotiationView, NegotiationDto>(StatusCodes.Status200OK,
            render => negotiations.CancelAsync(User.RequiredSupplierId(), negotiationId, HttpContext.CorrelationId(), render, ct),
            NegotiationDtoMapper.ToDto);

    /// <summary>RF-09. Un SUPPLIER recibe FORBIDDEN sin importar el id.</summary>
    [HttpPost("{negotiationId}/retry")]
    [Authorize(Roles = Roles.Operator)]
    [ProducesResponseType<NegotiationDto>(StatusCodes.Status200OK)]
    public Task<IActionResult> Retry(string negotiationId, CancellationToken ct) =>
        responder.StoredAsync<NegotiationView, NegotiationDto>(StatusCodes.Status200OK,
            render => negotiations.RetryAsync(User.UserId(), negotiationId, HttpContext.CorrelationId(), render, ct),
            NegotiationDtoMapper.ToDto);

    /// <summary>RF-09. Consulta la referencia antes de cerrar (SUP-13).</summary>
    [HttpPost("{negotiationId}/close")]
    [Authorize(Roles = Roles.Operator)]
    [ProducesResponseType<NegotiationDto>(StatusCodes.Status200OK)]
    public Task<IActionResult> Close(string negotiationId, CancellationToken ct) =>
        responder.StoredAsync<NegotiationView, NegotiationDto>(StatusCodes.Status200OK,
            render => negotiations.CloseAsync(User.UserId(), negotiationId, HttpContext.CorrelationId(), render, ct),
            NegotiationDtoMapper.ToDto);

    /// <summary>RF-04. Ajena o inexistente: NOT_FOUND idéntico (ES-11).</summary>
    [HttpGet("{negotiationId}")]
    [Authorize(Roles = $"{Roles.Supplier},{Roles.Operator}")]
    [ProducesResponseType<NegotiationDetailDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Get(string negotiationId, CancellationToken ct) =>
        responder.Ok(NegotiationDtoMapper.ToDetail(
            await negotiations.GetAsync(User.Role(), User.SupplierId(), negotiationId, HttpContext.CorrelationId(), ct)));

    /// <summary>RF-05 y RF-08: el alcance lo fija el rol.</summary>
    [HttpGet]
    [Authorize(Roles = $"{Roles.Supplier},{Roles.Operator}")]
    [ProducesResponseType<PagedResponse<NegotiationSummaryDto>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> List(
        [FromQuery] string? status, [FromQuery] PaginationQuery paging, CancellationToken ct) =>
        responder.Ok(NegotiationDtoMapper.ToPage(
            await negotiations.ListAsync(User.Role(), User.SupplierId(), status, paging.Page, paging.PageSize, HttpContext.CorrelationId(), ct)));
}