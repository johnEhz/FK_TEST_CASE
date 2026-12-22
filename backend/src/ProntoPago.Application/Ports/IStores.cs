namespace ProntoPago.Application.Ports;

public sealed record InvoiceData(string Id, decimal Amount, DateOnly DueDate, string Status);

public interface IInvoiceStore
{
    /// <summary>Solo facturas del proveedor, ordenadas por id.</summary>
    Task<IReadOnlyList<InvoiceData>> ListBySupplierAsync(string supplierId, CancellationToken ct);

    /// <summary>Las del proveedor que coinciden con los ids. Un id ajeno o inexistente simplemente no aparece (SUP-04).</summary>
    Task<IReadOnlyList<InvoiceData>> FindBySupplierAsync(string supplierId, IReadOnlyCollection<string> ids, CancellationToken ct);
}

public sealed record QuoteItem(
    string InvoiceId, decimal Amount, int TermDays, decimal AnnualRate, decimal Discount, decimal Commission, decimal Net);

public sealed record QuoteTotals(decimal Amount, decimal Discount, decimal Commission, decimal Net);

/// <summary>Cotización QUOTED con los valores congelados (ADR-010).</summary>
public sealed record Quote(
    Guid Id, string SupplierId, DateOnly ValueDate, DateTimeOffset CreatedAt, DateTimeOffset ExpiresAt,
    IReadOnlyList<QuoteItem> Items, QuoteTotals Totals);

public interface INegotiationStore
{
    /// <summary>
    /// Guarda la cotización, sus ítems con is_active = 0 y la fila de auditoría en una sola transacción.
    /// No toca facturas ni cupo (RN-10).
    /// </summary>
    /// <param name="beforeCommit">Se ejecuta dentro de la transacción, antes del commit (guarda la respuesta idempotente).</param>
    Task CreateQuoteAsync(Quote quote, string actor, string correlationId,
        Func<CancellationToken, Task> beforeCommit, CancellationToken ct);
}

public sealed record PayerCreditData(string Id, string Name, decimal Limit, decimal Reserved, decimal Used);

public sealed record SupplierCreditData(string Id, string Name, decimal? Limit, decimal Reserved, decimal Used);

public interface ICreditStore
{
    Task<PayerCreditData> GetPayerAsync(CancellationToken ct);

    Task<IReadOnlyList<SupplierCreditData>> GetSuppliersAsync(CancellationToken ct);
}

