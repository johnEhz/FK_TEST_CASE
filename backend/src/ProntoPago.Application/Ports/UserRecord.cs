namespace ProntoPago.Application.Ports;

/// <summary>Usuario con 1..N roles (ADR-021), en el orden SUPPLIER, OPERATOR. SupplierId es nulo si no tiene el rol SUPPLIER.</summary>
public sealed record UserRecord(
    string Id, string Email, string DisplayName, string PasswordHash, IReadOnlyList<string> Roles, string? SupplierId);