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

    /// <summary>Etiqueta de la cifra neta: solo una negociación desembolsada ya fue pagada.</summary>
    public static string NetLabel(string status) => status switch
    {
        NegotiationStatuses.Disbursed => "Neto pagado",
        NegotiationStatuses.Cancelled or NegotiationStatuses.Closed or NegotiationStatuses.Expired => "Neto",
        _ => "Neto a recibir",
    };

    /// <summary>Color del texto del estado: oscuro, con contraste AA sobre su fondo suave y sobre blanco.</summary>
    public static Color Color(string status) => status switch
    {
        NegotiationStatuses.Disbursed => Rgb(0x0B, 0x5C, 0x3E),
        NegotiationStatuses.Confirmed => Rgb(0x0B, 0x4F, 0x6C),
        NegotiationStatuses.Disbursing => Rgb(0x6B, 0x42, 0x00),
        NegotiationStatuses.DisbursementFailed => Rgb(0x8C, 0x1D, 0x13),
        NegotiationStatuses.Cancelled => Rgb(0x3F, 0x46, 0x50),
        NegotiationStatuses.Closed => Rgb(0x2B, 0x34, 0x40),
        NegotiationStatuses.Expired => Rgb(0x6E, 0x3A, 0x0C),
        NegotiationStatuses.Quoted => Rgb(0x1E, 0x3A, 0x5F),
        _ => PdfPalette.Text,
    };

    /// <summary>Fondo suave de la pastilla.</summary>
    public static Color Background(string status) => status switch
    {
        NegotiationStatuses.Disbursed => Rgb(0xCD, 0xEF, 0xE0),
        NegotiationStatuses.Confirmed => Rgb(0xD3, 0xEB, 0xF5),
        NegotiationStatuses.Disbursing => Rgb(0xFC, 0xEB, 0xC5),
        NegotiationStatuses.DisbursementFailed => Rgb(0xF9, 0xD6, 0xD2),
        NegotiationStatuses.Cancelled => Rgb(0xE3, 0xE6, 0xEA),
        NegotiationStatuses.Closed => Rgb(0xD5, 0xDA, 0xE0),
        NegotiationStatuses.Expired => Rgb(0xF3, 0xE2, 0xD0),
        NegotiationStatuses.Quoted => Rgb(0xDC, 0xE8, 0xF7),
        _ => Rgb(0xE3, 0xE6, 0xEA),
    };
    private static Color Rgb(byte r, byte g, byte b) => MigraDoc.DocumentObjectModel.Color.FromRgb(r, g, b);
}