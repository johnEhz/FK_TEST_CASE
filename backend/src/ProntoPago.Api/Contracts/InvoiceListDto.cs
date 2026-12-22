using ProntoPago.Application.Ports;

namespace ProntoPago.Api.Contracts;

public sealed record InvoiceListDto(string ValueDate, PageView<InvoiceDto> Page);