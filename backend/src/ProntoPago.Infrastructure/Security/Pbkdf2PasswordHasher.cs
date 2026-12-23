using System.Security.Cryptography;
using Microsoft.Extensions.Options;
using ProntoPago.Application.Ports;
using ProntoPago.Infrastructure.Options;

namespace ProntoPago.Infrastructure.Security;

/// <summary>PBKDF2-SHA256. Formato: pbkdf2-sha256$iteraciones$sal$hash (base64).</summary>
public sealed class Pbkdf2PasswordHasher(IOptions<PasswordHashOptions> options) : IPasswordHasher
{
    private const string Prefix = "pbkdf2-sha256";
    private const int SaltBytes = 16;
    private const int HashBytes = 32;

    // Hash ficticio fijo, creado al construir el servicio: el primer login de un correo inexistente no paga el costo extra (ADR-024).
    private readonly string _dummy = Create("dummy-password-for-timing", options.Value.Iterations);

    public string Hash(string password) => Create(password, options.Value.Iterations);

    public bool Verify(string password, string? hash)
    {
        var effective = hash ?? _dummy;
        var parts = effective.Split('$');
        if (parts.Length != 4 || parts[0] != Prefix || !int.TryParse(parts[1], out var iterations) || iterations < 1)
        {
            return false;
        }

        var salt = Convert.FromBase64String(parts[2]);
        var expected = Convert.FromBase64String(parts[3]);
        var actual = Rfc2898DeriveBytes.Pbkdf2(password, salt, iterations, HashAlgorithmName.SHA256, expected.Length);
        return CryptographicOperations.FixedTimeEquals(actual, expected) && hash is not null;
    }

    private static string Create(string password, int iterations)
    {
        var salt = RandomNumberGenerator.GetBytes(SaltBytes);
        var hash = Rfc2898DeriveBytes.Pbkdf2(password, salt, iterations, HashAlgorithmName.SHA256, HashBytes);
        return $"{Prefix}${iterations}${Convert.ToBase64String(salt)}${Convert.ToBase64String(hash)}";
    }
}

