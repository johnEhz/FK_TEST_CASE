namespace ProntoPago.Api.Contracts;

public sealed record LoginResponse(
    string AccessToken, string TokenType, DateTimeOffset ExpiresAt, string ActiveRole, IReadOnlyList<string> Roles, string UserId, string? SupplierId);