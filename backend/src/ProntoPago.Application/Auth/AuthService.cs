using ProntoPago.Application.Ports;
using ProntoPago.Domain.Errors;

namespace ProntoPago.Application.Auth;

public sealed record LoginResult(string AccessToken, DateTimeOffset ExpiresAt, string Role, string UserId, string? SupplierId);

public sealed class AuthService(IUserStore users, IPasswordHasher hasher, ITokenIssuer tokens)
{
    public async Task<LoginResult> LoginAsync(string email, string password, CancellationToken ct)
    {
        var user = await users.FindByEmailAsync(email.Trim().ToLowerInvariant(), ct);
        // Se verifica siempre, también sin usuario, para igualar tiempos (ADR-012 punto 9).
        var ok = hasher.Verify(password, user?.PasswordHash);
        if (user is null || !ok)
        {
            throw new ProntoPagoException(ErrorCode.Unauthenticated, "Credenciales inválidas.");
        }

        var token = tokens.Issue(user.Id, user.Role, user.SupplierId);
        return new LoginResult(token.AccessToken, token.ExpiresAt, user.Role, user.Id, user.SupplierId);
    }
}
