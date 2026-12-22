namespace ProntoPago.Api.Contracts;

public sealed record DemoUserDto(string Email, string DisplayName, IReadOnlyList<string> Roles, string? SupplierId);