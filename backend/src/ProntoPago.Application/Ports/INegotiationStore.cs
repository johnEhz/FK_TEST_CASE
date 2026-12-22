namespace ProntoPago.Application.Ports;

public interface INegotiationStore
{
    /// <summary>
    /// Guarda la cotización, sus ítems con is_active = 0 y la fila de auditoría en una sola transacción.
    /// No toca facturas ni cupo (RN-10).
    /// </summary>
    /// <param name="beforeCommit">Se ejecuta dentro de la transacción, antes del commit (guarda la respuesta idempotente).</param>
    Task CreateQuoteAsync(Quote quote, string actor, string correlationId,
        Func<CancellationToken, Task> beforeCommit, CancellationToken ct);
}
