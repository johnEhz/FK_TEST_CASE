namespace ProntoPago.Application.Ports;

/// <summary>Tesorería no respondió: el resultado es desconocido (RN-17).</summary>
public sealed class TreasuryTimeoutException(string message) : Exception(message);
