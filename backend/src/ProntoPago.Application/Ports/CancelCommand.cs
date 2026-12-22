namespace ProntoPago.Application.Ports;

public sealed record CancelCommand(Guid Id, string SupplierId, DateTimeOffset Now, DateTimeOffset SystemNow, string CorrelationId);
