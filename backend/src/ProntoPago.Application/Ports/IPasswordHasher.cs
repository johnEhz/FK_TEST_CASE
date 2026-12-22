namespace ProntoPago.Application.Ports;

public interface IPasswordHasher
{
    string Hash(string password);

    /// <summary>Verifica contra <paramref name="hash"/>. Con hash nulo compara contra uno ficticio (igual costo, ADR-012 punto 9).</summary>
    bool Verify(string password, string? hash);
}
