using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using ProntoPago.Api.Http;
using ProntoPago.Application.Ports;

namespace ProntoPago.Api.Responses;

/// <summary>
/// Resultado de éxito de un controlador (ADR-020): arma el sobre { data, meta } con el correlationId de la solicitud y lo escribe.
/// <see cref="Render"/> produce el mismo cuerpo para la respuesta que RN-18 guarda con la clave de idempotencia.
/// Los errores no pasan por aquí: salen por <see cref="ErrorWriter"/> con el formato de docs/api/errors.md.
/// </summary>
public sealed class ApiResult : IActionResult
{
    private const string JsonContentType = "application/json; charset=utf-8";

    private readonly int _status;
    private readonly Func<string, object>? _envelope;

    private ApiResult(int status, Func<string, object>? envelope)
    {
        _status = status;
        _envelope = envelope;
    }

    public static ApiResult Ok<T>(T data) => new(StatusCodes.Status200OK, correlationId => ApiResponse.Ok(data, correlationId));

    public static ApiResult Created<T>(T data) => new(StatusCodes.Status201Created, correlationId => ApiResponse.Ok(data, correlationId));

    public static ApiResult Accepted<T>(T data) => new(StatusCodes.Status202Accepted, correlationId => ApiResponse.Ok(data, correlationId));

    public static ApiResult Invoices(InvoiceListDto list) =>
        new(StatusCodes.Status200OK, correlationId => ApiResponse.OkList(list.Items, list.ValueDate, correlationId));

    public static ApiResult Page<T>(PageView<T> page) =>
        new(StatusCodes.Status200OK, correlationId => PagedResponse.From(page, correlationId));

    public static ApiResult NoContent() => new(StatusCodes.Status204NoContent, null);

    public StoredResponse Render(string correlationId, JsonSerializerOptions json) =>
        new(_status, _envelope is null ? string.Empty : JsonSerializer.Serialize(_envelope(correlationId), json));

    public async Task ExecuteResultAsync(ActionContext context)
    {
        var http = context.HttpContext;
        var json = http.RequestServices.GetRequiredService<IOptions<JsonOptions>>().Value.JsonSerializerOptions;
        var rendered = Render(ErrorWriter.CorrelationOf(http), json);
        http.Response.StatusCode = rendered.Status;
        if (_envelope is not null)
        {
            http.Response.ContentType = JsonContentType;
            await http.Response.WriteAsync(rendered.Body, http.RequestAborted);
        }
    }
}