using System.ComponentModel.DataAnnotations;

namespace ProntoPago.Infrastructure.Options;

public sealed class PdfOptions
{
    /// <summary>Tope de negociaciones del PDF global (ADR-025 punto 8).</summary>
    [Range(1, 1000)]
    public int MaxNegotiations { get; set; } = 100;
}