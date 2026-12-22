using ProntoPago.Application.Auth;

namespace ProntoPago.Api.Mappers;

public static class AuthDtoMapper
{
    public static LoginResponse ToDto(LoginResult r) => new(r.AccessToken, "Bearer", r.ExpiresAt, r.Role, r.UserId, r.SupplierId);
}