namespace ProntoPago.Api.Contracts;

public sealed record LoginResponse(
    string AccessToken, string TokenType, DateTimeOffset ExpiresAt, string Role, string UserId, string? SupplierId);
