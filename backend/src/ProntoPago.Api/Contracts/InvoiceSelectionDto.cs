namespace ProntoPago.Api.Contracts;

public sealed record InvoiceSelectionDto(
    int Count, string TotalAmount, int MinTermDays, int MaxTermDays,
    IReadOnlyList<InvoiceSelectionItemDto> Items, CreditImpactDto CreditImpact);