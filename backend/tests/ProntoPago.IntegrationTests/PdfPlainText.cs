using System.Text;
using UglyToad.PdfPig;

namespace ProntoPago.IntegrationTests;

/// <summary>Extrae el texto de un PDF para comprobar su contenido.</summary>
public static class PdfPlainText
{
    public static string Read(byte[] pdf)
    {
        using var document = PdfDocument.Open(pdf);
        var text = new StringBuilder();
        foreach (var page in document.GetPages())
        {
            text.AppendLine(string.Join(" ", page.GetWords().Select(w => w.Text)));
        }

        return text.ToString();
    }
}