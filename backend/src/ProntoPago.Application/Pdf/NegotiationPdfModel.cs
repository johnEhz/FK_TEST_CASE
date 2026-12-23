using ProntoPago.Application.Ports;

namespace ProntoPago.Application.Pdf;

/// <summary>Modelo de lectura del PDF, sin tipos de PDF. Todo valor sale de la base (ADR-025 punto 7).</summary>
/// <param name="IsGlobal">Listado global con portada y total general; si no, el detalle de una negociación.</param>
/// <param name="FilterLabel">Estado en minúsculas o "todas".</param>
/// <param name="SupplierScope">Id del proveedor del token, o nulo para el operador (todas).</param>
public sealed record NegotiationPdfModel(
    bool IsGlobal, string FilterLabel, string? SupplierScope, DateTimeOffset GeneratedAt, string CorrelationId,
    string PayerId, string PayerName, IReadOnlyList<NegotiationDetailView> Negotiations, QuoteTotals GrandTotals);