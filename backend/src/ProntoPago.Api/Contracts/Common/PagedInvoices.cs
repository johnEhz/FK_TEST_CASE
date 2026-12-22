namespace ProntoPago.Api.Contracts.Common;

/// <summary>Sobre de la pagina de facturas: { data: Invoice[], meta con paginacion y valueDate } (ADR-022).</summary>
public sealed record PagedInvoices(IReadOnlyList<InvoiceDto> Data, InvoicePageMeta Meta);
