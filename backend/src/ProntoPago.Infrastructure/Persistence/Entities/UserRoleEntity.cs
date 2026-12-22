namespace ProntoPago.Infrastructure.Persistence.Entities;

/// <summary>Un rol de un usuario (ADR-021). Clave primaria compuesta (user_id, role).</summary>
public sealed class UserRoleEntity
{
    public string UserId { get; set; } = "";
    public string Role { get; set; } = "";
}