namespace ProntoPago.Application.Ports;

/// <summary>
/// Clave de la solicitud en curso (la fija el middleware). Permite que un caso de uso guarde la respuesta
/// como COMPLETED dentro de la misma transacción que sus efectos (ADR-006 punto 6).
/// </summary>
public interface IIdempotencyScope
{
    bool IsActive { get; }

    void Begin(string callerId, string key);

    /// <summary>Debe llamarse dentro de la transacción de los efectos, justo antes del commit.</summary>
    Task CompleteAsync(int responseStatus, string responseBody, CancellationToken ct);
}
