using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ProntoPago.Api.Extensions;
using ProntoPago.Api.Responses;
using ProntoPago.Application.Credit;
using ProntoPago.Domain;

namespace ProntoPago.Api.Controllers;

[ApiController]
[Route("api/v1/credit")]
public sealed class CreditController(CreditService credit, ApiResponder responder) : ControllerBase
{
    /// <summary>RF-07. La forma depende del rol (SUP-10).</summary>
    [HttpGet]
    [Authorize(Roles = $"{Roles.Supplier},{Roles.Operator}")]
    [ProducesResponseType<CreditDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Get(CancellationToken ct) =>
        responder.Ok(CreditDtoMapper.ToDto(await credit.GetAsync(User.Role(), User.SupplierId(), ct)));
}
