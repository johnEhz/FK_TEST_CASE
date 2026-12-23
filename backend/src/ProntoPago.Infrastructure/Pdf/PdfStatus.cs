using MigraDoc.DocumentObjectModel;
using ProntoPago.Domain.Negotiations;

namespace ProntoPago.Infrastructure.Pdf;

/// <summary>Estado de la negociacion en espanol y su color de pastilla.</summary>
public static class PdfStatus
{
    public static string Label(string status) => status switch
    {
        NegotiationStatuses.Disbursed => "Desembolsada",
        NegotiationStatuses.Confirmed => "Confirmada",
        NegotiationStatuses.Disbursing => "En desembolso",
        NegotiationStatuses.DisbursementFailed => "Falló el desembolso",
        NegotiationStatuses.Cancelled => "Cancelada",
        NegotiationStatuses.Closed => "Cerrada",
        NegotiationStatuses.Expired => "Vencida",
        NegotiationStatuses.Quoted => "Cotizada",
        _ => status,
    };

    /// <summary>Colores con contraste suficiente para texto blanco sobre ellos y para texto de color sobre blanco.</summary>
    public static Color Color(string status) => status switch
    {
        NegotiationStatuses.Disbursed => PdfPalette.Accent,
        NegotiationStatuses.Confirmed => Rgb(0x1D, 0x4E, 0xB8),
        NegotiationStatuses.Disbursing => Rgb(0xA1, 0x5C, 0x00),
        NegotiationStatuses.DisbursementFailed => Rgb(0xB4, 0x23, 0x18),
        NegotiationStatuses.Cancelled => Rgb(0x5B, 0x63, 0x70),
        NegotiationStatuses.Closed => Rgb(0x33, 0x3D, 0x4A),
        NegotiationStatuses.Expired => Rgb(0x8A, 0x4B, 0x12),
        NegotiationStatuses.Quoted => Rgb(0x5B, 0x3F, 0xB5),
        _ => PdfPalette.Muted,
    };

    private static Color Rgb(byte r, byte g, byte b) => MigraDoc.DocumentObjectModel.Color.FromRgb(r, g, b);
}