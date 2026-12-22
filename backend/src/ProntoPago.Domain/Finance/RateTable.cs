namespace ProntoPago.Domain.Finance;

public sealed record RateTier(int FromDays, int ToDays, decimal Rate);

/// <summary>RN-04: tasa anual por tramo de plazo (Anexo A). Aplica a la factura completa.</summary>
public sealed class RateTable
{
    private readonly IReadOnlyList<RateTier> _tiers;

    public RateTable(IEnumerable<RateTier> tiers)
    {
        _tiers = tiers.OrderBy(t => t.FromDays).ToList();
        if (_tiers.Count == 0)
        {
            throw new ArgumentException("La tabla de tasas no puede estar vacía.", nameof(tiers));
        }
    }

    /// <summary>Null si el plazo no cae en ningún tramo.</summary>
    public decimal? RateFor(int termDays) =>
        _tiers.FirstOrDefault(t => termDays >= t.FromDays && termDays <= t.ToDays)?.Rate;
}
