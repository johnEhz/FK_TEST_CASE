using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ProntoPago.Application.Auth;

namespace ProntoPago.Api.Controllers;

/// <summary>Cuentas de la semilla para la pantalla de ingreso (ADR-021 punto 6). Existe solo con Development y Dev:EnableHooks, como /dev.</summary>
[ApiController]
[Route("api/v1/auth/demo-users")]
[AllowAnonymous]
public sealed class DemoUsersController(AuthService auth) : ControllerBase
{
    [HttpGet]
    [ProducesResponseType<ApiResponse<IReadOnlyList<DemoUserDto>>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> List(CancellationToken ct) =>
        ApiResult.Ok(AuthDtoMapper.ToDto(await auth.ListDemoUsersAsync(ct)));
}