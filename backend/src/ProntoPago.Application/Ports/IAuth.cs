namespace ProntoPago.Application.Ports;

public sealed record UserRecord(string Id, string Email, string PasswordHash, string Role, string? SupplierId);

public interface IUserStore
{
    Task<UserRecord?> FindByEmailAsync(string email, CancellationToken ct);
}

public interface IPasswordHasher
{
    string Hash(string password);

    /// <summary>Verifica contra <paramref name="hash"/>. Con hash nulo compara contra uno ficticio (igual costo, ADR-012 punto 9).</summary>
    bool Verify(string password, string? hash);
}

public sealed record IssuedToken(string AccessToken, DateTimeOffset ExpiresAt);

public interface ITokenIssuer
{
    IssuedToken Issue(string userId, string role, string? supplierId);
}
