using Microsoft.Extensions.Logging;
using ProntoPago.Application.Ports;
using ProntoPago.Domain;
using ProntoPago.Domain.Errors;

namespace ProntoPago.Application.Auth;

/// <summary>Login y cambio de rol (ADR-021). El token lleva un solo rol activo.</summary>
public sealed class AuthService(
    IUserStore users, IPasswordHasher hasher, ITokenIssuer tokens, ICorrelationContext correlation, ILogger<AuthService> logger)
{
    public async Task<LoginResult> LoginAsync(string email, string password, string? role, CancellationToken ct)
    {
        var user = await users.FindByEmailAsync(email.Trim().ToLowerInvariant(), ct);
        // Se verifica siempre, tambien sin usuario, para igualar tiempos (ADR-012 punto 9).
        var ok = hasher.Verify(password, user?.PasswordHash);
        if (user is null || !ok)
        {
            throw new ProntoPagoException(ErrorCode.Unauthenticated, "Credenciales inválidas.");
        }

        // El rol se evalua despues de la credencial: no revela los roles de una cuenta ajena (ADR-021 punto 3).
        var active = role is null ? DefaultRole(user) : Choose(user, role);
        logger.LogInformation("Login de {UserId}: rol activo {NewRole}, correlationId {CorrelationId}", user.Id, active, correlation.Id);
        return Issue(user, active);
    }

    /// <summary>Emite un token nuevo con otro rol del usuario. Los roles se leen de la base, no del token.</summary>
    public async Task<LoginResult> SwitchRoleAsync(string userId, string currentRole, string role, CancellationToken ct)
    {
        var user = await users.FindByIdAsync(userId, ct)
            ?? throw new ProntoPagoException(ErrorCode.Unauthenticated, "Se requiere un token válido.");
        var active = Choose(user, role);
        logger.LogInformation("Cambio de rol de {UserId}: {PreviousRole} a {NewRole}, correlationId {CorrelationId}",
            user.Id, currentRole, active, correlation.Id);
        return Issue(user, active);
    }

    public async Task<IReadOnlyList<DemoUser>> ListDemoUsersAsync(CancellationToken ct) =>
        (await users.ListAsync(ct)).Select(u => new DemoUser(u.Email, u.DisplayName, u.Roles, u.SupplierId)).ToList();

    private static string DefaultRole(UserRecord user) =>
        user.Roles.Count == 1 ? user.Roles[0] : Roles.Supplier; // el de menor privilegio (ADR-021 punto 3)

    private static string Choose(UserRecord user, string role)
    {
        if (!Roles.All.Contains(role))
        {
            throw new ProntoPagoException(ErrorCode.ValidationError, "La solicitud tiene datos inválidos.",
                [new FieldError("role", "INVALID_VALUE", "Use SUPPLIER u OPERATOR.")]);
        }

        return user.Roles.Contains(role)
            ? role
            : throw new ProntoPagoException(ErrorCode.RoleNotAssigned, "El usuario no tiene el rol pedido.");
    }

    private LoginResult Issue(UserRecord user, string active)
    {
        var supplierId = active == Roles.Supplier ? user.SupplierId : null;
        var token = tokens.Issue(user.Id, active, supplierId);
        return new LoginResult(token.AccessToken, token.ExpiresAt, active, user.Roles, user.Id, supplierId);
    }
}