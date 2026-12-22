namespace ProntoPago.Application.Ports;

public sealed record IdempotencyRecord(
    string CallerId,
    string Key,
    string RequestHash,
    IdempotencyStatus Status,
    int? ResponseStatus,
    string? ResponseBody,
    DateTimeOffset LockedUntil);
