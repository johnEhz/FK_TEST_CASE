using ProntoPago.Application.Ports;
using ProntoPago.Domain.Calendar;
using ProntoPago.Domain.Errors;
using ProntoPago.Domain.Invoices;

namespace ProntoPago.Application.Invoices;

public sealed record InvoiceView(
    string Id, decimal Amount, DateOnly DueDate, string Status, string DisplayStatus, int TermDays, bool Eligible, IReadOnlyList<InvoiceError> Reasons);
