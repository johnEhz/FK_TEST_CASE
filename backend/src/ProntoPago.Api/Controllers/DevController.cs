using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ProntoPago.Api.Extensions;
using ProntoPago.Api.Responses;
using ProntoPago.Application.Ports;
using ProntoPago.Domain;
using ProntoPago.Infrastructure.Dev;

namespace ProntoPago.Api.Controllers;

/// <summary>Ganchos de desarrollo (ADR-014 punto 10). Existe solo con Development y Dev:EnableHooks.</summary>
[ApiController]
[Route("api/v1/dev")]
[Authorize(Roles = Roles.Operator)]
public sealed class DevController(DevHooksService hooks, IClock clock, ApiResponder responder) : ControllerBase
{
    [HttpPut("clock")]
    [ProducesResponseType<ClockState>(StatusCodes.Status200OK)]
    public IActionResult SetClock(ClockRequest request)
    {
        var mode = hooks.ApplyClock(request.Mode, request.Instant);
        return responder.Ok(new ClockState(mode.ToString(), clock.Now));
    }

    [HttpPut("treasury")]
    [ProducesResponseType<TreasuryModeResponse>(StatusCodes.Status200OK)]
    public async Task<IActionResult> SetTreasury(TreasuryModeRequest request, CancellationToken ct)
    {
        var applied = await hooks.ApplyTreasuryAsync(request.Mode, request.TransientFailures, ct);
        return responder.Ok(new TreasuryModeResponse(applied.Mode, applied.TransientFailures));
    }

    [HttpGet("treasury/payments")]
    [ProducesResponseType<ListResponse<TreasuryPaymentDto>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Payments(CancellationToken ct) =>
        responder.Ok(DevDtoMapper.ToDto(await hooks.ListPaymentsAsync(ct), clock.Now.Offset));

    [HttpPost("negotiations/{negotiationId}/republish-disbursement")]
    [ProducesResponseType<PublishedMessageDto>(StatusCodes.Status202Accepted)]
    public async Task<IActionResult> Republish(string negotiationId, CancellationToken ct) =>
        responder.Accepted(new PublishedMessageDto(await hooks.RepublishAsync(negotiationId, HttpContext.CorrelationId(), ct)));

    [HttpPost("reset")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Reset(CancellationToken ct)
    {
        await hooks.ResetAsync(ct);
        return responder.NoContent();
    }
}