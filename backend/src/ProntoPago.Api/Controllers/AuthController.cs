using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ProntoPago.Application.Auth;

namespace ProntoPago.Api.Controllers;

[ApiController]
[Route("api/v1/auth")]
public sealed class AuthController(AuthService auth) : ControllerBase
{
    /// <summary>Ingreso de desarrollo (RF-F1). No lleva Idempotency-Key (SUP-11).</summary>
    [HttpPost("login")]
    [AllowAnonymous]
    [ProducesResponseType<ApiResponse<LoginResponse>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Login(LoginRequest request, CancellationToken ct) =>
        ApiResult.Ok(AuthDtoMapper.ToDto(await auth.LoginAsync(request.Email, request.Password, request.Role, ct)));

    /// <summary>Cambia el rol activo y emite un token nuevo (ADR-021). Cualquier rol con JWT; sin Idempotency-Key.</summary>
    [HttpPost("switch-role")]
    [ProducesResponseType<ApiResponse<LoginResponse>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> SwitchRole(SwitchRoleRequest request, CancellationToken ct) =>
        ApiResult.Ok(AuthDtoMapper.ToDto(await auth.SwitchRoleAsync(User.UserId(), User.Role(), request.Role, ct)));
}