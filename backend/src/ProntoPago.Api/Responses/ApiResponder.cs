using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using ProntoPago.Application.Ports;

namespace ProntoPago.Api.Responses;

/// <summary>
/// Único lugar donde se construyen las respuestas exitosas: mismo serializador, mismo tipo de contenido y mismos códigos para todas las rutas.
/// Los errores salen siempre por <c>ErrorWriter</c> (formato estable de docs/api/errors.md).
/// </summary>
public sealed class ApiResponder(IOptions<Microsoft.AspNetCore.Mvc.JsonOptions> json)
{
    private const string JsonContentType = "application/json; charset=utf-8";

    public IActionResult Ok<T>(T dto) => Content(StatusCodes.Status200OK, Serialize(dto));

    public IActionResult Created<T>(T dto) => Content(StatusCodes.Status201Created, Serialize(dto));

    public IActionResult Accepted<T>(T dto) => Content(StatusCodes.Status202Accepted, Serialize(dto));

    public IActionResult NoContent() => new StatusCodeResult(StatusCodes.Status204NoContent);

    /// <summary>
    /// Escrituras idempotentes (RN-18): el mismo texto JSON se guarda con la clave dentro de la transacción de los efectos y se devuelve al cliente.
    /// <paramref name="invoke"/> recibe el renderizador que debe pasar al caso de uso.
    /// </summary>
    public async Task<IActionResult> StoredAsync<TView, TDto>(
        int status, Func<Func<TView, StoredResponse>, Task> invoke, Func<TView, TDto> map)
    {
        string? body = null;
        await invoke(view =>
        {
            body = Serialize(map(view));
            return new StoredResponse(status, body);
        });
        return Content(status, body ?? throw new InvalidOperationException("El caso de uso no renderizó la respuesta."));
    }

    private string Serialize<T>(T dto) => JsonSerializer.Serialize(dto, json.Value.JsonSerializerOptions);

    private static ContentResult Content(int status, string body) =>
        new() { Content = body, ContentType = JsonContentType, StatusCode = status };
}