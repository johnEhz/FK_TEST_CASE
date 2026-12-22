namespace ProntoPago.Domain.Negotiations;

/// <summary>RN-10 y SUP-03: la cotización vence a los 15 minutos o a las 00:00 del negocio, lo primero.</summary>
public sealed class QuotePolicy(TimeSpan ttl)
{
    public TimeSpan Ttl { get; } = ttl;

    /// <param name="createdAt">Instante con el desfase del negocio (UTC-5).</param>
    public DateTimeOffset ExpiresAt(DateTimeOffset createdAt)
    {
        var nextMidnight = new DateTimeOffset(createdAt.Date.AddDays(1), createdAt.Offset);
        var byTtl = createdAt + Ttl;
        return byTtl < nextMidnight ? byTtl : nextMidnight;
    }
}
