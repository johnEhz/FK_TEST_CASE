namespace ProntoPago.Application.Ports;

public sealed record NegotiationView(
    Guid Id, string Status, string SupplierId, DateOnly ValueDate, DateTimeOffset CreatedAt, DateTimeOffset ExpiresAt,
    DateTimeOffset? ConfirmedAt, IReadOnlyList<QuoteItem> Items, QuoteTotals Totals, string? PaymentReference,
    int DisbursementCycle, bool PaymentUnconfirmed);

public sealed record TimelineEvent(
    int Sequence, DateTimeOffset OccurredAt, string Type, string? FromStatus, string? ToStatus, string Actor,
    string CorrelationId, string Note, string? CreditScope, string? CreditMovement, decimal? Amount, int? Attempt, string? Outcome);

public sealed record NegotiationDetailView(NegotiationView Negotiation, IReadOnlyList<TimelineEvent> Timeline);

public sealed record NegotiationSummary(
    Guid Id, string Status, string SupplierId, DateOnly ValueDate, DateTimeOffset CreatedAt, DateTimeOffset ExpiresAt,
    int InvoiceCount, QuoteTotals Totals, bool PaymentUnconfirmed);

public sealed record PageView<T>(IReadOnlyList<T> Items, int Page, int PageSize, int TotalItems, int TotalPages);

public sealed record ConfirmCommand(
    Guid Id, string SupplierId, DateTimeOffset Now, DateOnly ValueDate, DateTimeOffset SystemNow,
    string PaymentReference, string CorrelationId);

public sealed record CancelCommand(Guid Id, string SupplierId, DateTimeOffset Now, DateTimeOffset SystemNow, string CorrelationId);

/// <summary>RF-09: reintentar o cerrar una DISBURSEMENT_FAILED. El operador no tiene alcance por proveedor.</summary>
public sealed record OperatorCommand(Guid Id, string OperatorId, DateTimeOffset Now, DateTimeOffset SystemNow, string CorrelationId);

/// <summary>
/// Cada escritura es una transacción con UPDATE condicionales (ADR-005, ADR-008). <c>beforeCommit</c> corre dentro de la
/// transacción con el resultado final, para guardar la respuesta idempotente junto con los efectos (ADR-006 punto 6).
/// </summary>
public interface INegotiationOperations
{
    Task<NegotiationView> ConfirmAsync(ConfirmCommand command, Func<NegotiationView, CancellationToken, Task> beforeCommit, CancellationToken ct);

    Task<NegotiationView> CancelAsync(CancelCommand command, Func<NegotiationView, CancellationToken, Task> beforeCommit, CancellationToken ct);

    /// <summary>RF-09: DISBURSEMENT_FAILED a DISBURSING, ciclo + 1, mensaje nuevo en el outbox (ADR-008 punto 7).</summary>
    Task<NegotiationView> RetryAsync(OperatorCommand command, Func<NegotiationView, CancellationToken, Task> beforeCommit, CancellationToken ct);

    /// <summary>RF-09: consulta la referencia y, si no hay pago, cierra y libera (ADR-008 punto 8).</summary>
    Task<NegotiationView> CloseAsync(OperatorCommand command, Func<NegotiationView, CancellationToken, Task> beforeCommit, CancellationToken ct);

    /// <summary>Barrido QUOTED a EXPIRED de todas las vencidas (ADR-011 punto 1).</summary>
    Task SweepExpiredAsync(DateTimeOffset now, string correlationId, CancellationToken ct);

    /// <summary>Null si no existe o es de otro proveedor. <paramref name="supplierScope"/> nulo = operador. Aplica antes el vencimiento (ADR-011).</summary>
    Task<NegotiationDetailView?> GetAsync(string? supplierScope, Guid id, DateTimeOffset now, string correlationId, CancellationToken ct);

    Task<PageView<NegotiationSummary>> ListAsync(
        string? supplierScope, string? status, int page, int pageSize, DateTimeOffset now, string correlationId, CancellationToken ct);
}
