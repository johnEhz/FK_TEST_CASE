using ProntoPago.Application.Ports;
using ProntoPago.Domain.Calendar;
using ProntoPago.Domain.Errors;
using ProntoPago.Domain.Invoices;

namespace ProntoPago.Application.Invoices;

public sealed record InvoiceListView(DateOnly ValueDate, IReadOnlyList<InvoiceView> Items);
