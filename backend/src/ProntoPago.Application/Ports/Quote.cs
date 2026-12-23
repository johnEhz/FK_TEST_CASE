namespace ProntoPago.Application.Ports;

/// <summary>Cotización QUOTED con los valores congelados (ADR-010).</summary>
public sealed record Quote(
    Guid Id, string SupplierId, DateOnly ValueDate, DateTimeOffset CreatedAt, DateTimeOffset ExpiresAt,
    IReadOnlyList<QuoteItem> Items, QuoteTotals Totals, CreditImpact? CreditImpact = null);
