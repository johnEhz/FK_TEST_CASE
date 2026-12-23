using ProntoPago.Domain.Errors;

namespace ProntoPago.Application.Invoices;

public sealed record InvoiceSelectionItemView(
    string InvoiceId, DateOnly DueDate, int TermDays, decimal Amount, bool Eligible, IReadOnlyList<InvoiceError> Reasons);