namespace ProntoPago.Application.Ports;

/// <summary>Error temporal de tesorería: no se ejecutó el pago (ADR-017).</summary>
public sealed class TreasuryTransientException(string message) : Exception(message);
