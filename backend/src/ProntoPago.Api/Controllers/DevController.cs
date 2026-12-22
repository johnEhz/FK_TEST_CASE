using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ProntoPago.Domain;
using ProntoPago.Infrastructure.Dev;

namespace ProntoPago.Api.Controllers;

/// <summary>Ganchos de desarrollo (ADR-014 punto 10). Existe solo con Development y Dev:EnableHooks.</summary>
[ApiController]
[Route("api/v1/dev")]
[Authorize(Roles = Roles.Operator)]
public sealed class DevController(DevHooksService hooks) : ControllerBase
{
    [HttpPut("clock")]
    [ProducesResponseType<ApiResponse<ClockState>>(StatusCodes.Status200OK)]
    public IActionResult SetClock(ClockRequest request) =>
        ApiResult.Ok(DevDtoMapper.ToDto(hooks.ApplyClock(request.Mode, request.Instant)));

    [HttpPut("treasury")]
    [ProducesResponseType<ApiResponse<TreasuryModeResponse>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> SetTreasury(TreasuryModeRequest request, CancellationToken ct) =>
        ApiResult.Ok(DevDtoMapper.ToDto(await hooks.ApplyTreasuryAsync(request.Mode, request.TransientFailures, ct)));

    [HttpGet("treasury/payments")]
    [ProducesResponseType<ApiResponse<IReadOnlyList<TreasuryPaymentDto>>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Payments(CancellationToken ct) =>
        ApiResult.Ok(DevDtoMapper.ToDto(await hooks.ListPaymentsAsync(ct)));

    [HttpPost("negotiations/{negotiationId}/republish-disbursement")]
    [ProducesResponseType<ApiResponse<PublishedMessageDto>>(StatusCodes.Status202Accepted)]
    public async Task<IActionResult> Republish(string negotiationId, CancellationToken ct) =>
        ApiResult.Accepted(DevDtoMapper.ToPublished(await hooks.RepublishAsync(negotiationId, ct)));

    [HttpPost("reset")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Reset(CancellationToken ct)
    {
        await hooks.ResetAsync(ct);
        return ApiResult.NoContent();
    }
}