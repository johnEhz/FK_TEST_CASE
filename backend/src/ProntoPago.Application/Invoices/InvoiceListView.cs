using ProntoPago.Application.Ports;

namespace ProntoPago.Application.Invoices;

public sealed record InvoiceListView(DateOnly ValueDate, PageView<InvoiceView> Page);