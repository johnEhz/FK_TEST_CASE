namespace ProntoPago.Application.Ports;

/// <summary>Identificador de correlación de la solicitud en curso (RN-20). Lo fija el borde HTTP; los casos de uso solo lo leen.</summary>
public interface ICorrelationContext
{
    string Id { get; }
}
