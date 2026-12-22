namespace ProntoPago.Application.Ports;

/// <summary>Proyeccion informativa del cupo de una cotizacion QUOTED (ADR-024). No reserva nada (RN-10).</summary>
public sealed record CreditImpact(
    DateTimeOffset AsOf, decimal ToReserve, CreditProjectionData Payer, CreditProjectionData? Supplier, bool Sufficient);