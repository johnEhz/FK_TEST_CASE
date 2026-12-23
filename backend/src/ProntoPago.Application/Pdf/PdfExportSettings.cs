namespace ProntoPago.Application.Pdf;

/// <summary>Tope de negociaciones por PDF global (<c>Pdf:MaxNegotiations</c>, ADR-025 punto 8).</summary>
public sealed record PdfExportSettings(int MaxNegotiations);