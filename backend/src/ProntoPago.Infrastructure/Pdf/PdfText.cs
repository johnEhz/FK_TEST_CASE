using System.Globalization;

namespace ProntoPago.Infrastructure.Pdf;

/// <summary>Formato de texto del PDF. Igual que el JSON: montos con 2 decimales y tasas con 4 (ADR-003, ADR-025 punto 9).</summary>
public static class PdfText
{
    public static string Money(decimal value) => value.ToString("0.00", CultureInfo.InvariantCulture);

    public static string Rate(decimal value) => value.ToString("0.0000", CultureInfo.InvariantCulture);

    public static string Instant(DateTimeOffset value) => value.ToString("yyyy-MM-dd HH:mm:ss zzz", CultureInfo.InvariantCulture);

    public static string Date(DateOnly value) => value.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    /// <summary>Recorta a un largo máximo por celda (ADR-025 punto 7). Los saltos de línea pasan a espacio.</summary>
    public static string Clip(string? value, int max)
    {
        var text = (value ?? string.Empty).Replace('\r', ' ').Replace('\n', ' ').Replace('\t', ' ');
        return text.Length <= max ? text : string.Concat(text.AsSpan(0, max - 1), "…");
    }
}