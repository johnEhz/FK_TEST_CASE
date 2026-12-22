using ProntoPago.Application.Invoices;
using ProntoPago.Application.Ports;

namespace ProntoPago.Api.Mappers;

public static class InvoiceDtoMapper
{
    public static InvoiceListDto ToDto(InvoiceListView r) => new(Fmt.Date(r.ValueDate),
        new PageView<InvoiceDto>(r.Page.Items.Select(i => new InvoiceDto(
            i.Id, Fmt.Money(i.Amount), Fmt.Date(i.DueDate), i.Status, i.DisplayStatus, i.TermDays, i.Eligible,
            i.Reasons.Select(x => new InvoiceReasonDto(x.Code, x.Message)).ToList())).ToList(),
            r.Page.Page, r.Page.PageSize, r.Page.TotalItems, r.Page.TotalPages));
}