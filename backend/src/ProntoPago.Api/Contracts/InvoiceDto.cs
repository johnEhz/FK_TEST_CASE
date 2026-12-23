namespace ProntoPago.Api.Contracts;

public sealed record InvoiceDto(
    string Id, string Amount, string DueDate, string Status, string DisplayStatus, int TermDays, bool Eligible, IReadOnlyList<InvoiceReasonDto> IneligibleReasons);
