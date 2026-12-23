namespace ProntoPago.Api.Contracts;

public sealed record InvoiceSelectionItemDto(
    string InvoiceId, string DueDate, int TermDays, string Amount, bool Eligible, IReadOnlyList<InvoiceReasonDto> Reasons);