namespace ProntoPago.Application.Ports;

public sealed record UserRecord(string Id, string Email, string PasswordHash, string Role, string? SupplierId);
