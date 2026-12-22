namespace ProntoPago.Application.Ports;

public sealed record TimelineEvent(
    int Sequence, DateTimeOffset OccurredAt, string Type, string? FromStatus, string? ToStatus, string Actor,
    string CorrelationId, string Note, string? CreditScope, string? CreditMovement, decimal? Amount, int? Attempt, string? Outcome);
