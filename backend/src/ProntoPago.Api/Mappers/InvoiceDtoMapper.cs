using ProntoPago.Application.Invoices;

namespace ProntoPago.Api.Mappers;

public static class InvoiceDtoMapper
{
    public static InvoiceListDto ToDto(InvoiceListView r) => new(Fmt.Date(r.ValueDate), r.Items.Select(i => new InvoiceDto(
        i.Id, Fmt.Money(i.Amount), Fmt.Date(i.DueDate), i.Status, i.TermDays, i.Eligible,
        i.Reasons.Select(x => new InvoiceReasonDto(x.Code, x.Message)).ToList())).ToList());
}