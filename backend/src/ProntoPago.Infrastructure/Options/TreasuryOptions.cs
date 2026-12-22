using System.ComponentModel.DataAnnotations;

namespace ProntoPago.Infrastructure.Options;

public sealed class TreasuryOptions
{
    /// <summary>OK, TRANSIENT_ERROR, TIMEOUT_AFTER_SUCCESS o PERMANENT_REJECTION. /dev/treasury lo cambia en dev_settings.</summary>
    public string Mode { get; set; } = "OK";

    [Range(0, 10)]
    public int TransientFailures { get; set; } = 2;

    /// <summary>RN-16: intentos por ciclo.</summary>
    [Range(1, 10)]
    public int MaxAttemptsPerCycle { get; set; } = 3;

    /// <summary>Espera antes del intento n+1 (RN-16, creciente). Si hay menos valores se repite el último.</summary>
    public List<int> BackoffSeconds { get; set; } = [1, 2, 4];

    /// <summary>Debe ser menor que Worker:LeaseSeconds (ADR-007 punto 8).</summary>
    [Range(1, 600)]
    public int CallTimeoutSeconds { get; set; } = 10;
}
