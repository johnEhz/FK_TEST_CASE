namespace ProntoPago.Application.Ports;

/// <summary>RF-09: reintentar o cerrar una DISBURSEMENT_FAILED. El operador no tiene alcance por proveedor.</summary>
public sealed record OperatorCommand(Guid Id, string OperatorId, DateTimeOffset Now, DateTimeOffset SystemNow, string CorrelationId);
