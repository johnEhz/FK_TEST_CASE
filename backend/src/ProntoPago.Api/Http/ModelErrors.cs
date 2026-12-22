using ProntoPago.Domain.Errors;

namespace ProntoPago.Api.Http;

public static class ModelErrors
{
    /// <summary>Convierte una clave de ModelState en un campo del contrato. Los errores de JSON no exponen detalles internos.</summary>
    public static FieldError ToField(string key, string message)
    {
        var name = key.StartsWith("$.", StringComparison.Ordinal) ? key[2..] : key;
        name = string.IsNullOrEmpty(name) ? "body" : char.ToLowerInvariant(name[0]) + name[1..];
        var fromJson = key.StartsWith('$') || key.Length == 0;
        return new FieldError(name, fromJson ? "INVALID" : "INVALID_VALUE",
            fromJson ? "Valor o propiedad no válidos." : message);
    }
}
