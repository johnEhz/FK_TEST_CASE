namespace ProntoPago.Domain.Errors;

/// <summary>La base de datos siguió en contención tras los reintentos (B-01). La API responde 503 con Retry-After.</summary>
public sealed class ServiceBusyException(string message, Exception inner) : Exception(message, inner);