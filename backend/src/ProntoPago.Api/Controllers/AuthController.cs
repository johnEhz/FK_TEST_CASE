using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ProntoPago.Api.Responses;
using ProntoPago.Application.Auth;

namespace ProntoPago.Api.Controllers;

[ApiController]
[Route("api/v1/auth")]
public sealed class AuthController(AuthService auth, ApiResponder responder) : ControllerBase
{
    /// <summary>Ingreso de desarrollo (RF-F1). No lleva Idempotency-Key (SUP-11).</summary>
    [HttpPost("login")]
    [AllowAnonymous]
    [ProducesResponseType<LoginResponse>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Login(LoginRequest request, CancellationToken ct) =>
        responder.Ok(AuthDtoMapper.ToDto(await auth.LoginAsync(request.Email, request.Password, ct)));
}