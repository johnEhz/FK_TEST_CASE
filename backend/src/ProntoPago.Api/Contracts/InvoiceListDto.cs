namespace ProntoPago.Api.Contracts;

public sealed record InvoiceListDto(string ValueDate, IReadOnlyList<InvoiceDto> Items);
