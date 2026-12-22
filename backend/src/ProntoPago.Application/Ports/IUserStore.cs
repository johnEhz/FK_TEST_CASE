namespace ProntoPago.Application.Ports;

public interface IUserStore
{
    Task<UserRecord?> FindByEmailAsync(string email, CancellationToken ct);

    Task<UserRecord?> FindByIdAsync(string userId, CancellationToken ct);

    /// <summary>Todos los usuarios, por correo. Sirve a GET /auth/demo-users.</summary>
    Task<IReadOnlyList<UserRecord>> ListAsync(CancellationToken ct);
}