using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ProntoPago.Application.Auth;

namespace ProntoPago.Api.Controllers;

public sealed record LoginRequest(
    [Required, StringLength(254)] string Email,
    [Required, StringLength(200)] string Password);

public sealed record LoginResponse(
    string AccessToken, string TokenType, DateTimeOffset ExpiresAt, string Role, string UserId, string? SupplierId);

[ApiController]
[Route("api/v1/auth")]
public sealed class AuthController(AuthService auth) : ControllerBase
{
    /// <summary>Ingreso de desarrollo (RF-F1). No lleva Idempotency-Key (SUP-11).</summary>
    [HttpPost("login")]
    [AllowAnonymous]
    [ProducesResponseType(typeof(LoginResponse), StatusCodes.Status200OK)]
    public async Task<LoginResponse> Login(LoginRequest request, CancellationToken ct)
    {
        var r = await auth.LoginAsync(request.Email, request.Password, ct);
        return new LoginResponse(r.AccessToken, "Bearer", r.ExpiresAt, r.Role, r.UserId, r.SupplierId);
    }
}

