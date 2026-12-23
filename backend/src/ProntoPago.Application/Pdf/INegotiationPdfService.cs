namespace ProntoPago.Application.Pdf;

/// <summary>RF-04 y RF-05/RF-08 en PDF (ADR-025). El rol y el proveedor salen del token.</summary>
public interface INegotiationPdfService
{
    /// <summary>Detalle de una negociación. Ajena o inexistente: NOT_FOUND idéntico (ES-11).</summary>
    Task<PdfDocumentResult> ExportOneAsync(string role, string? supplierId, string id, CancellationToken ct);

    /// <summary>Listado global. <paramref name="unsupportedParameters"/> son los parámetros recibidos que no se aceptan (page, pageSize).</summary>
    Task<PdfDocumentResult> ExportAllAsync(
        string role, string? supplierId, string? status, IReadOnlyCollection<string> unsupportedParameters, CancellationToken ct);
}