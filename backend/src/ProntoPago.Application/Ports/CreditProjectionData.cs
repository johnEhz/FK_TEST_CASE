namespace ProntoPago.Application.Ports;

/// <summary>
/// ADR-024 y ADR-028. Limit solo en la proyeccion del proveedor.
/// AvailableAfter = max(0, antes - toReserve), nunca negativo. Shortfall = max(0, toReserve - antes).
/// </summary>
public sealed record CreditProjectionData(decimal? Limit, decimal AvailableBefore, decimal AvailableAfter, decimal Shortfall);