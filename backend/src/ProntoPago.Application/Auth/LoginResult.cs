namespace ProntoPago.Application.Auth;

/// <summary>Respuesta de login y switch-role (ADR-021). SupplierId solo con rol activo SUPPLIER.</summary>
public sealed record LoginResult(
    string AccessToken, DateTimeOffset ExpiresAt, string ActiveRole, IReadOnlyList<string> Roles, string UserId, string? SupplierId);