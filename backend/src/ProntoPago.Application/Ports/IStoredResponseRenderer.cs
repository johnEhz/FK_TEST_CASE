namespace ProntoPago.Application.Ports;

/// <summary>
/// Produce la respuesta que RN-18 guarda con la clave de idempotencia, dentro de la transacción de los efectos.
/// La implementa el borde HTTP: el caso de uso no conoce el formato del cuerpo.
/// </summary>
public interface IStoredResponseRenderer
{
    StoredResponse Render(Quote quote);

    StoredResponse Render(NegotiationView negotiation);
}
