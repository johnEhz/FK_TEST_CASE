using System.ComponentModel.DataAnnotations;

namespace ProntoPago.Infrastructure.Options;

public sealed class WorkerOptions
{
    /// <summary>Las pruebas que no ejercitan el desembolso lo apagan para observar CONFIRMED.</summary>
    public bool Enabled { get; set; } = true;

    [Range(10, 60_000)]
    public int PollMilliseconds { get; set; } = 1000;

    /// <summary>Retrasa el primer proceso de un mensaje nuevo (ADR-007 punto 5, SUP-07).</summary>
    [Range(0, 3600)]
    public int InitialDelaySeconds { get; set; }

    [Range(1, 3600)]
    public int LeaseSeconds { get; set; } = 30;

    [Range(1, 3600)]
    public int SweepSeconds { get; set; } = 30;
}
