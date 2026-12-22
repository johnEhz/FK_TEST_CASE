using ProntoPago.Application.Ports;
using ProntoPago.Domain.Calendar;
using ProntoPago.Domain.Errors;
using ProntoPago.Domain.Invoices;

namespace ProntoPago.Application.Invoices;

public sealed record InvoiceView(
    string Id, decimal Amount, DateOnly DueDate, string Status, int TermDays, bool Eligible, IReadOnlyList<InvoiceError> Reasons);

public sealed record InvoiceListView(DateOnly ValueDate, IReadOnlyList<InvoiceView> Items);

/// <summary>RF-01: facturas del proveedor con elegibilidad y motivos.</summary>
public sealed class InvoiceQueryService(IInvoiceStore invoices, IClock clock, BusinessCalendar calendar)
{
    public async Task<InvoiceListView> ListAsync(string supplierId, CancellationToken ct)
    {
        var valueDate = calendar.ValueDate(clock.BusinessDate);
        var rows = await invoices.ListBySupplierAsync(supplierId, ct);
        var items = rows.Select(r =>
        {
            var term = BusinessCalendar.TermDays(valueDate, r.DueDate);
            var reasons = Eligibility.Evaluate(r.Id, r.Status, r.Amount, term);
            return new InvoiceView(r.Id, r.Amount, r.DueDate, r.Status, term, reasons.Count == 0, reasons);
        }).ToList();
        return new InvoiceListView(valueDate, items);
    }
}
