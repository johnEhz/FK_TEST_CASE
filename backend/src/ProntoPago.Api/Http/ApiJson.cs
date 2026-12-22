using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Unicode;

namespace ProntoPago.Api.Http;

/// <summary>
/// Configuración JSON única de la API (cuerpos de éxito, errores y respuestas guardadas por RN-18).
/// Escribe los caracteres no ASCII tal cual en UTF-8 ("inválidas", no "inv\u00E1lidas") y sigue escapando
/// &lt;, &gt;, &amp; y ' (no usa UnsafeRelaxedJsonEscaping).
/// </summary>
public static class ApiJson
{
    public static readonly JavaScriptEncoder Encoder = JavaScriptEncoder.Create(UnicodeRanges.All);

    /// <summary>Opciones propias para los errores, que no pasan por MVC.</summary>
    public static readonly JsonSerializerOptions ErrorOptions = new(JsonSerializerDefaults.Web)
    {
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        Encoder = Encoder,
    };
}
