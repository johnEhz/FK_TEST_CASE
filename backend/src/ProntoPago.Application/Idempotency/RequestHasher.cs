using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace ProntoPago.Application.Idempotency;

/// <summary>
/// Hash canónico del contenido de una escritura (ADR-006 punto 3):
/// SHA-256 de METHOD + ruta + cuerpo JSON con claves ordenadas, sin espacios y con <c>invoiceIds</c> ordenado.
/// </summary>
public static class RequestHasher
{
    public static string Hash(string method, string path, ReadOnlySpan<byte> body)
    {
        var text = $"{method.ToUpperInvariant()}\n{path}\n{Canonical(body)}";
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(text)));
    }

    public static string Canonical(ReadOnlySpan<byte> body)
    {
        if (body.IsEmpty)
        {
            return string.Empty;
        }

        try
        {
            var node = JsonNode.Parse(body);
            return Canon(node, null)?.ToJsonString() ?? "null";
        }
        catch (JsonException)
        {
            // Un cuerpo que no es JSON se compara tal cual; el endpoint lo rechazará con VALIDATION_ERROR.
            return Convert.ToBase64String(body);
        }
    }

    private static JsonNode? Canon(JsonNode? node, string? property)
    {
        switch (node)
        {
            case JsonObject obj:
                var sorted = new JsonObject();
                foreach (var key in obj.Select(p => p.Key).OrderBy(k => k, StringComparer.Ordinal))
                {
                    sorted[key] = Canon(obj[key], key);
                }

                return sorted;
            case JsonArray arr:
                var items = arr.Select(i => Canon(i, null)).ToList();
                if (property == "invoiceIds" && items.All(i => i is JsonValue v && v.TryGetValue<string>(out _)))
                {
                    items = items.OrderBy(i => i!.GetValue<string>(), StringComparer.Ordinal).ToList();
                }

                return new JsonArray(items.ToArray());
            default:
                return node?.DeepClone();
        }
    }
}
