using ProntoPago.Application.Ports;
using ProntoPago.Domain.Errors;

namespace ProntoPago.Application.Auth;

public sealed record LoginResult(string AccessToken, DateTimeOffset ExpiresAt, string Role, string UserId, string? SupplierId);
