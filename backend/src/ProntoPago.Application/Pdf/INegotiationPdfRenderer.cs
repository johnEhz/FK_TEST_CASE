namespace ProntoPago.Application.Pdf;

/// <summary>Puerto del generador de PDF. Solo el adaptador de Infrastructure conoce la librería.</summary>
public interface INegotiationPdfRenderer
{
    byte[] Render(NegotiationPdfModel model);
}