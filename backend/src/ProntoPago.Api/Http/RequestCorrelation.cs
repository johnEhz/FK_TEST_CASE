using ProntoPago.Application.Ports;

namespace ProntoPago.Api.Http;

/// <summary>El correlationId sale del contexto de la solicitud que fijó <see cref="CorrelationMiddleware"/>.</summary>
public sealed class RequestCorrelation(IHttpContextAccessor accessor) : ICorrelationContext
{
    public string Id => ErrorWriter.CorrelationOf(
        accessor.HttpContext ?? throw new InvalidOperationException("No hay una solicitud HTTP en curso."));
}