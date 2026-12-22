namespace ProntoPago.Api.Contracts;

public sealed record ClockState(string Mode, DateTimeOffset Now);
