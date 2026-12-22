using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ProntoPago.Application.Credit;
using ProntoPago.Domain;

namespace ProntoPago.Api.Controllers;

[ApiController]
[Route("api/v1/suppliers")]
public sealed class SuppliersController(CreditService credit, ApiResponder responder) : ControllerBase
{
    /// <summary>RF-X1 / SUP-22. Solo OPERATOR. Exige Idempotency-Key y queda en la auditoría.</summary>
    [HttpPut("{supplierId}/credit-limit")]
    [Authorize(Roles = Roles.Operator)]
    [ProducesResponseType<SupplierCreditDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> SetCreditLimit(string supplierId, SetCreditLimitRequest request, CancellationToken ct) =>
        responder.Ok(CreditDtoMapper.ToDto(
            await credit.SetSupplierLimitAsync(User.UserId(), supplierId, request.Limit, HttpContext.CorrelationId(), ct)));
}
