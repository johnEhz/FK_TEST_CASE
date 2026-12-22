namespace ProntoPago.Infrastructure.Persistence.Entities;

// Filas de las tablas que BE-1 toca. Las tablas de negociación, outbox y tesorería llegan con BE-2/BE-3.
// Dinero: decimal en el modelo, centavos enteros en la base (ADR-001, conversor en AppDbContext).

public sealed class UserEntity
{
    public string Id { get; set; } = "";
    public string Email { get; set; } = "";
    public string PasswordHash { get; set; } = "";
    public string DisplayName { get; set; } = "";
    public List<UserRoleEntity> Roles { get; set; } = [];
    public string? SupplierId { get; set; }
}
