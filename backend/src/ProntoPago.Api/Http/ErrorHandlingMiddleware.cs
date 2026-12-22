using ProntoPago.Domain.Errors;

namespace ProntoPago.Api.Http;

/// <summary>Manejador global: traduce excepciones al formato estable. Nunca devuelve trazas ni mensajes internos.</summary>
public sealed class ErrorHandlingMiddleware(RequestDelegate next, ILogger<ErrorHandlingMiddleware> logger)
{
    public async Task InvokeAsync(HttpContext context)
    {
        try
        {
            await next(context);
        }
        catch (ProntoPagoException ex) when (!context.Response.HasStarted)
        {
            await ErrorWriter.WriteAsync(context, ex);
            return;
        }
        catch (OperationCanceledException) when (context.RequestAborted.IsCancellationRequested)
        {
            return;
        }
        catch (Exception ex) when (!context.Response.HasStarted)
        {
            logger.LogError(ex, "Error inesperado en {Method} {Path}", context.Request.Method, context.Request.Path.Value);
            await ErrorWriter.WriteAsync(context, ErrorCode.InternalError, "Ocurrió un error inesperado.");
            return;
        }

        // Respuestas vacías de 401/403/404 (ruta inexistente, rol insuficiente) con el mismo formato estable.
        var response = context.Response;
        if (!response.HasStarted && response.ContentLength is null or 0 && string.IsNullOrEmpty(response.ContentType))
        {
            switch (response.StatusCode)
            {
                case StatusCodes.Status401Unauthorized:
                    await ErrorWriter.WriteAsync(context, ErrorCode.Unauthenticated, "Se requiere un token válido.");
                    break;
                case StatusCodes.Status403Forbidden:
                    await ErrorWriter.WriteAsync(context, ErrorCode.Forbidden, "No tiene permiso para esta operación.");
                    break;
                case StatusCodes.Status404NotFound:
                    await ErrorWriter.WriteAsync(context, ErrorCode.NotFound, "Recurso no encontrado.");
                    break;
            }
        }
    }
}
