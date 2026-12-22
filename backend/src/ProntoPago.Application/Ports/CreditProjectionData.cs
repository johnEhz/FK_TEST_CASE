namespace ProntoPago.Application.Ports;

/// <summary>ADR-024. Limit solo en la proyeccion del proveedor. AvailableAfter puede ser negativo solo aqui (RN-12 protege el cupo almacenado).</summary>
public sealed record CreditProjectionData(decimal? Limit, decimal AvailableBefore, decimal AvailableAfter);