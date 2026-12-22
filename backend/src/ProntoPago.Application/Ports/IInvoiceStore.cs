namespace ProntoPago.Application.Ports;

public interface IInvoiceStore
{
    /// <summary>
    /// Pagina de facturas del proveedor, ordenadas por vencimiento y luego por id. Filtro, orden y conteo se hacen en la base.
    /// </summary>
    Task<PageView<InvoiceData>> PageAsync(InvoiceFilter filter, int page, int pageSize, CancellationToken ct);

    /// <summary>Las del proveedor que coinciden con los ids. Un id ajeno o inexistente simplemente no aparece (SUP-04).</summary>
    Task<IReadOnlyList<InvoiceData>> FindBySupplierAsync(string supplierId, IReadOnlyCollection<string> ids, CancellationToken ct);
}