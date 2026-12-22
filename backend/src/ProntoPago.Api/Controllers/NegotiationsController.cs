using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ProntoPago.Application.Negotiations;
using ProntoPago.Domain;

namespace ProntoPago.Api.Controllers;

[ApiController]
[Route("api/v1/negotiations")]
public sealed class NegotiationsController(
    NegotiationService negotiations, SimulateService simulate) : ControllerBase
{
    /// <summary>RF-02. Crea la cotización en QUOTED. No reserva cupo ni facturas.</summary>
    [HttpPost("simulate")]
    [Authorize(Roles = Roles.Supplier)]
    [ProducesResponseType<ApiResponse<NegotiationDto>>(StatusCodes.Status201Created)]
    public async Task<IActionResult> Simulate(SimulateRequest request, CancellationToken ct) =>
        ApiResult.Created(NegotiationDtoMapper.ToDto(await simulate.SimulateAsync(User.RequiredSupplierId(), request.InvoiceIds!, ct)));

    /// <summary>RF-03. Responde sin esperar el desembolso.</summary>
    [HttpPost("{negotiationId}/confirm")]
    [Authorize(Roles = Roles.Supplier)]
    [ProducesResponseType<ApiResponse<NegotiationDto>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Confirm(string negotiationId, CancellationToken ct) =>
        ApiResult.Ok(NegotiationDtoMapper.ToDto(await negotiations.ConfirmAsync(User.RequiredSupplierId(), negotiationId, ct)));

    /// <summary>RF-06.</summary>
    [HttpPost("{negotiationId}/cancel")]
    [Authorize(Roles = Roles.Supplier)]
    [ProducesResponseType<ApiResponse<NegotiationDto>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Cancel(string negotiationId, CancellationToken ct) =>
        ApiResult.Ok(NegotiationDtoMapper.ToDto(await negotiations.CancelAsync(User.RequiredSupplierId(), negotiationId, ct)));

    /// <summary>RF-09. Un SUPPLIER recibe FORBIDDEN sin importar el id.</summary>
    [HttpPost("{negotiationId}/retry")]
    [Authorize(Roles = Roles.Operator)]
    [ProducesResponseType<ApiResponse<NegotiationDto>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Retry(string negotiationId, CancellationToken ct) =>
        ApiResult.Ok(NegotiationDtoMapper.ToDto(await negotiations.RetryAsync(User.UserId(), negotiationId, ct)));

    /// <summary>RF-09. Consulta la referencia antes de cerrar (SUP-13).</summary>
    [HttpPost("{negotiationId}/close")]
    [Authorize(Roles = Roles.Operator)]
    [ProducesResponseType<ApiResponse<NegotiationDto>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Close(string negotiationId, CancellationToken ct) =>
        ApiResult.Ok(NegotiationDtoMapper.ToDto(await negotiations.CloseAsync(User.UserId(), negotiationId, ct)));
    /// <summary>RF-04. Ajena o inexistente: NOT_FOUND idéntico (ES-11).</summary>
    [HttpGet("{negotiationId}")]
    [Authorize(Roles = $"{Roles.Supplier},{Roles.Operator}")]
    [ProducesResponseType<ApiResponse<NegotiationDetailDto>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Get(string negotiationId, CancellationToken ct) =>
        ApiResult.Ok(NegotiationDtoMapper.ToDetail(await negotiations.GetAsync(User.Role(), User.SupplierId(), negotiationId, ct)));

    /// <summary>RF-05 y RF-08: el alcance lo fija el rol.</summary>
    [HttpGet]
    [Authorize(Roles = $"{Roles.Supplier},{Roles.Operator}")]
    [ProducesResponseType<PagedResponse<NegotiationSummaryDto>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> List(
        [FromQuery] string? status, [FromQuery] PaginationQuery paging, CancellationToken ct) =>
        ApiResult.Page(NegotiationDtoMapper.ToPage(
            await negotiations.ListAsync(User.Role(), User.SupplierId(), status, paging.Page, paging.PageSize, ct)));
}