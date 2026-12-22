namespace ProntoPago.Api.Contracts;

public sealed record InvoiceDto(
    string Id, string Amount, string DueDate, string Status, int TermDays, bool Eligible, IReadOnlyList<InvoiceReasonDto> IneligibleReasons);
