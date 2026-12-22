namespace ProntoPago.Domain.Finance;

public static class Money
{
    /// <summary>RN-01: 2 decimales, mitad hacia arriba (0,005 sube a 0,01). Solo para valores positivos.</summary>
    public static decimal Round(decimal value) => Math.Round(value, 2, MidpointRounding.AwayFromZero);
}
