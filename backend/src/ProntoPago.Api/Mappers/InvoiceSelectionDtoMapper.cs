using ProntoPago.Application.Invoices;

namespace ProntoPago.Api.Mappers;

public static class InvoiceSelectionDtoMapper
{
    public static InvoiceSelectionDto ToDto(InvoiceSelectionView v) => new(
        v.Count, Fmt.Money(v.TotalAmount), v.MinTermDays, v.MaxTermDays,
        v.Items.Select(i => new InvoiceSelectionItemDto(
            i.InvoiceId, Fmt.Date(i.DueDate), i.TermDays, Fmt.Money(i.Amount), i.Eligible,
            i.Reasons.Select(r => new InvoiceReasonDto(r.Code, r.Message)).ToList())).ToList(),
        NegotiationDtoMapper.ToImpact(v.CreditImpact)!);
}