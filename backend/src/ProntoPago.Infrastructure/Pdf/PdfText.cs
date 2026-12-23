using System.Globalization;

namespace ProntoPago.Infrastructure.Pdf;

/// <summary>Formato de texto del PDF. Los montos salen de la base ya redondeados: aqui solo se les da formato, nunca se recalculan.</summary>
public static class PdfText
{
    /// <summary>Zona del negocio (UTC-5, Anexo A). Las horas del PDF se muestran en esta zona.</summary>
    public static readonly TimeSpan BusinessOffset = TimeSpan.FromHours(-5);

    /// <summary>"$12,700.50": signo de dolar, separador de miles y 2 decimales.</summary>
    public static string Money(decimal value) => "$" + value.ToString("#,##0.00", CultureInfo.InvariantCulture);

    /// <summary>La tasa se guarda como fraccion (0.1050) y se muestra como "10.50 %".</summary>
    public static string Rate(decimal value) => (value * 100m).ToString("0.00", CultureInfo.InvariantCulture) + " %";

    public static string Term(int days) => days.ToString(CultureInfo.InvariantCulture) + " d";

    /// <summary>"2026-03-02 10:00 -05:00".</summary>
    public static string Instant(DateTimeOffset value) =>
        value.ToOffset(BusinessOffset).ToString("yyyy-MM-dd HH:mm zzz", CultureInfo.InvariantCulture);

    /// <summary>Hora local para la linea de tiempo: "2026-03-02 10:00".</summary>
    public static string LocalTime(DateTimeOffset value) =>
        value.ToOffset(BusinessOffset).ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture);

    public static string Date(DateOnly value) => value.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    /// <summary>Id corto de la negociacion: "#3F2B8C1E" (8 primeros caracteres del UUID).</summary>
    public static string ShortId(Guid id) => "#" + id.ToString("N")[..8].ToUpperInvariant();

    /// <summary>Recorta a un largo maximo por celda (ADR-025 punto 7). Los saltos de linea pasan a espacio.</summary>
    public static string Clip(string? value, int max)
    {
        var text = (value ?? string.Empty).Replace('\r', ' ').Replace('\n', ' ').Replace('\t', ' ');
        return text.Length <= max ? text : string.Concat(text.AsSpan(0, max - 1), ".");
    }
}