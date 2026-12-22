using ProntoPago.Application.Auth;

namespace ProntoPago.Api.Mappers;

public static class AuthDtoMapper
{
    public static LoginResponse ToDto(LoginResult r) =>
        new(r.AccessToken, "Bearer", r.ExpiresAt, r.ActiveRole, r.Roles, r.UserId, r.SupplierId);

    public static IReadOnlyList<DemoUserDto> ToDto(IReadOnlyList<DemoUser> users) =>
        users.Select(u => new DemoUserDto(u.Email, u.DisplayName, u.Roles, u.SupplierId)).ToList();
}