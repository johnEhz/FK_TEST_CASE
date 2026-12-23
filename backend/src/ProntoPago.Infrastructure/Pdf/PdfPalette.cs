using MigraDoc.DocumentObjectModel;

namespace ProntoPago.Infrastructure.Pdf;

/// <summary>Colores del estilo "Banca moderna" del PDF.</summary>
public static class PdfPalette
{
    public static readonly Color Header = Color.FromRgb(0x0B, 0x3D, 0x30);
    public static readonly Color Accent = Color.FromRgb(0x0E, 0x7C, 0x66);
    public static readonly Color TableHead = Color.FromRgb(0xE7, 0xF2, 0xEE);
    public static readonly Color Muted = Color.FromRgb(0x5F, 0x6B, 0x66);
    public static readonly Color Line = Color.FromRgb(0xD5, 0xE0, 0xDB);
    public static readonly Color Text = Color.FromRgb(0x1B, 0x26, 0x22);
    public static readonly Color White = Colors.White;
}