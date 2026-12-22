namespace ProntoPago.Api.Contracts;

public sealed record TimelineEventDto(
    int Sequence, DateTimeOffset OccurredAt, string Type, string? FromStatus, string? ToStatus, string Actor, string CorrelationId,
    string Note, string? CreditScope, string? CreditMovement, string? Amount, int? Attempt, string? Outcome);
