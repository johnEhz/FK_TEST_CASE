namespace ProntoPago.Application.Ports;

public interface IUserStore
{
    Task<UserRecord?> FindByEmailAsync(string email, CancellationToken ct);
}
