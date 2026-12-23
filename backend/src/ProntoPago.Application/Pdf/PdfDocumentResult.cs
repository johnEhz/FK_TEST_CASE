namespace ProntoPago.Application.Pdf;

/// <summary>Archivo generado: nombre determinista del contrato (ADR-025 punto 6) y bytes.</summary>
public sealed record PdfDocumentResult(string FileName, byte[] Content);