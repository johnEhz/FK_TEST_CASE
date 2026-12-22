using System.Net.Http.Json;
using System.Text.Json;

namespace ProntoPago.IntegrationTests;

/// <summary>Lectura de cuerpos JSON. Los éxitos llegan en el sobre { data, meta } (ADR-020): <see cref="ReadJsonAsync"/> devuelve <c>data</c>; los errores, el cuerpo completo.</summary>
public static class JsonBodies
{
    public static async Task<JsonElement> ReadJsonAsync(this HttpResponseMessage response) =>
        Unwrap(await response.Content.ReadFromJsonAsync<JsonElement>());

    public static async Task<JsonElement> ReadRawAsync(this HttpResponseMessage response) =>
        await response.Content.ReadFromJsonAsync<JsonElement>();

    public static JsonElement Unwrap(JsonElement body) =>
        body.ValueKind == JsonValueKind.Object && body.TryGetProperty("data", out var data) && body.TryGetProperty("meta", out _) ? data : body;
}