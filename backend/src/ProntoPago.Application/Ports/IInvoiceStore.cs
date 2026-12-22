namespace ProntoPago.Application.Ports;

public interface IInvoiceStore
{
    /// <summary>Solo facturas del proveedor, ordenadas por id.</summary>
    Task<IReadOnlyList<InvoiceData>> ListBySupplierAsync(string supplierId, CancellationToken ct);

    /// <summary>Las del proveedor que coinciden con los ids. Un id ajeno o inexistente simplemente no aparece (SUP-04).</summary>
    Task<IReadOnlyList<InvoiceData>> FindBySupplierAsync(string supplierId, IReadOnlyCollection<string> ids, CancellationToken ct);
}
