namespace ProntoPago.Application.Ports;

/// <summary>
/// La clave ya no estaba IN_PROGRESS al guardar la respuesta: otra solicitud la retomo. Quien la recibe no debe liberar la clave
/// (ya es de la otra solicitud); solo revierte sus efectos (B-03, REV-BE-4).
/// </summary>
public sealed class IdempotencyKeyLostException() : InvalidOperationException(
    "La clave de idempotencia ya no esta en curso; se revierte la operacion.");
