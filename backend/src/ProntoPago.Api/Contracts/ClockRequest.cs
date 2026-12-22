namespace ProntoPago.Api.Contracts;

public sealed record ClockRequest(string? Mode, DateTimeOffset? Instant);
