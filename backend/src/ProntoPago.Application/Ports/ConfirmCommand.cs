namespace ProntoPago.Application.Ports;

public sealed record ConfirmCommand(
    Guid Id, string SupplierId, DateTimeOffset Now, DateOnly ValueDate, DateTimeOffset SystemNow,
    string PaymentReference, string CorrelationId);
