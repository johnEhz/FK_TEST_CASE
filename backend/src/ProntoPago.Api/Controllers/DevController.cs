using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ProntoPago.Api.Contracts;
using ProntoPago.Api.Http;
using ProntoPago.Application.Ports;
using ProntoPago.Domain;
using ProntoPago.Domain.Errors;
using ProntoPago.Infrastructure.Dev;
using ProntoPago.Infrastructure.Options;
using ProntoPago.Infrastructure.Persistence;
using ProntoPago.Infrastructure.Treasury;

namespace ProntoPago.Api.Controllers;

/// <summary>Ganchos de desarrollo (ADR-014 punto 10). Existe solo con Development y Dev:EnableHooks.</summary>
[ApiController]
[Route("api/v1/dev")]
[Authorize(Roles = Roles.Operator)]
public sealed class DevController(
    DevHooksService hooks, DevSettings settings, SimulatedTreasuryGateway treasury, IClock clock) : ControllerBase
{
    [HttpPut("clock")]
    public ClockState SetClock(ClockRequest request)
    {
        if (!Enum.TryParse<ClockMode>(request.Mode, out var mode) || !Enum.IsDefined(mode))
        {
            throw Invalid("mode", "INVALID_VALUE", "Use System, Frozen o Running.");
        }

        if (mode != ClockMode.System && request.Instant is null)
        {
            throw Invalid("instant", "REQUIRED", "instant es obligatorio con Frozen y Running.");
        }

        hooks.SetClock(mode, request.Instant ?? clock.Now);
        return new ClockState(mode.ToString(), clock.Now);
    }

    [HttpPut("treasury")]
    public async Task<TreasuryModeResponse> SetTreasury(TreasuryModeRequest request, CancellationToken ct)
    {
        if (request.Mode is null || !DevSettings.Modes.Contains(request.Mode))
        {
            throw Invalid("mode", "INVALID_VALUE", "Use OK, TRANSIENT_ERROR, TIMEOUT_AFTER_SUCCESS o PERMANENT_REJECTION.");
        }

        var failures = request.TransientFailures ?? 2;
        if (failures is < 0 or > 10)
        {
            throw Invalid("transientFailures", "OUT_OF_RANGE", "transientFailures debe estar entre 0 y 10.");
        }

        await settings.SetTreasuryAsync(request.Mode, failures, ct);
        return new TreasuryModeResponse(request.Mode, failures);
    }

    [HttpGet("treasury/payments")]
    public async Task<TreasuryPaymentListDto> Payments(CancellationToken ct) =>
        new((await treasury.ListAsync(ct)).Select(p => new TreasuryPaymentDto(
            p.Reference, p.NegotiationId, p.SupplierId, Fmt.Money(p.Amount), p.ExecutedAt.ToOffset(clock.Now.Offset))).ToList());

    [HttpPost("negotiations/{negotiationId}/republish-disbursement")]
    public async Task<IActionResult> Republish(string negotiationId, CancellationToken ct)
    {
        var id = Guid.TryParse(negotiationId, out var g) ? g.ToString("D") : null;
        var messageId = id is null ? null : await hooks.RepublishAsync(id, ErrorWriter.CorrelationOf(HttpContext), ct);
        return messageId is null
            ? throw new ProntoPagoException(ErrorCode.NotFound, "Recurso no encontrado.")
            : StatusCode(StatusCodes.Status202Accepted, new PublishedMessageDto(Guid.Parse(messageId).ToString("D")));
    }

    [HttpPost("reset")]
    public async Task<IActionResult> Reset(CancellationToken ct)
    {
        await hooks.ResetAsync(ct);
        return NoContent();
    }

    private static ProntoPagoException Invalid(string field, string code, string message) =>
        new(ErrorCode.ValidationError, "La solicitud tiene datos inválidos.", [new FieldError(field, code, message)]);
}