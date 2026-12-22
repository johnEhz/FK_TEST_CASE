namespace ProntoPago.Application.Auth;

public sealed record DemoUser(string Email, string DisplayName, IReadOnlyList<string> Roles, string? SupplierId);