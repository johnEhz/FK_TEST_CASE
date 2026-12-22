namespace ProntoPago.Application.Ports;

public enum IdempotencyStatus
{
    InProgress,
    Completed,
}

public sealed record IdempotencyRecord(
    string CallerId,
    string Key,
    string RequestHash,
    IdempotencyStatus Status,
    int? ResponseStatus,
    string? ResponseBody,
    DateTimeOffset LockedUntil);

/// <summary>
/// Tabla de claves (ADR-006). Todos los instantes son del reloj del sistema, no del de negocio.
/// </summary>
public interface IIdempotencyStore
{
    /// <summary>INSERT atómico de la clave en IN_PROGRESS. False si (callerId, key) ya existe.</summary>
    Task<bool> TryBeginAsync(string callerId, string key, string requestHash, string correlationId,
        DateTimeOffset now, DateTimeOffset lockedUntil, DateTimeOffset expiresAt, CancellationToken ct);

    Task<IdempotencyRecord?> GetAsync(string callerId, string key, CancellationToken ct);

    /// <summary>Toma una clave huérfana (IN_PROGRESS con arrendamiento vencido y mismo hash). True si la ganó.</summary>
    Task<bool> TryTakeOverAsync(string callerId, string key, string requestHash,
        DateTimeOffset now, DateTimeOffset lockedUntil, CancellationToken ct);

    Task CompleteAsync(string callerId, string key, int responseStatus, string responseBody, CancellationToken ct);

    /// <summary>Borra la fila si sigue IN_PROGRESS (validación fallida o error inesperado).</summary>
    Task ReleaseAsync(string callerId, string key, CancellationToken ct);

    Task<int> PurgeExpiredAsync(DateTimeOffset now, CancellationToken ct);
}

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

public sealed record StoredResponse(int Status, string Body);
