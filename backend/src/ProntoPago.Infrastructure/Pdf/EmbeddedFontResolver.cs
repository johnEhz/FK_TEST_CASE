using System.Reflection;
using PdfSharp.Fonts;

namespace ProntoPago.Infrastructure.Pdf;

/// <summary>
/// Sirve Liberation Sans (SIL OFL 1.1, con tildes y ñ) desde recursos del ensamblado. En Linux no hay fuentes del sistema
/// que PDFsharp pueda usar (ADR-025 punto 2). Toda familia pedida se resuelve a esta fuente.
/// </summary>
public sealed class EmbeddedFontResolver : IFontResolver
{
    public const string Family = "Liberation Sans";
    private const string Regular = "LiberationSans-Regular";
    private const string Bold = "LiberationSans-Bold";

    public FontResolverInfo? ResolveTypeface(string familyName, bool isBold, bool isItalic) =>
        new(isBold ? Bold : Regular);

    public byte[]? GetFont(string faceName)
    {
        var assembly = typeof(EmbeddedFontResolver).Assembly;
        var resource = assembly.GetManifestResourceNames().Single(n => n.EndsWith(faceName + ".ttf", StringComparison.Ordinal));
        using var stream = assembly.GetManifestResourceStream(resource)!;
        using var copy = new MemoryStream();
        stream.CopyTo(copy);
        return copy.ToArray();
    }
}