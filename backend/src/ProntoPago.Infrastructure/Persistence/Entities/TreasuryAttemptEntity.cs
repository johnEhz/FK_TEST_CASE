namespace ProntoPago.Infrastructure.Persistence.Entities;

/// <summary>Contador de fallas del modo TRANSIENT_ERROR por referencia.</summary>
public sealed class TreasuryAttemptEntity
{
    public string Reference { get; set; } = "";
    public int Failures { get; set; }
}