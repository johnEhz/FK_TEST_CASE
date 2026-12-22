using ProntoPago.Application.Ports;
using ProntoPago.Domain.Calendar;
using ProntoPago.Domain.Errors;
using ProntoPago.Domain.Invoices;

namespace ProntoPago.Application.Invoices;

/// <summary>RF-01 y ADR-022: facturas del proveedor con elegibilidad y motivos, filtradas y paginadas.</summary>
public sealed class InvoiceQueryService(IInvoiceStore invoices, IClock clock, BusinessCalendar calendar)
{
    public async Task<InvoiceListView> ListAsync(
        string supplierId, string? status, string? eligible, int page, int pageSize, CancellationToken ct)
    {
        var eligibleFilter = Validate(status, eligible, page, pageSize);
        var valueDate = calendar.ValueDate(clock.BusinessDate);
        var rows = await invoices.PageAsync(new InvoiceFilter(supplierId, status, eligibleFilter, valueDate), page, pageSize, ct);
        // El motivo de cada fila lo sigue calculando Eligibility (una sola definicion de RN-08); el filtro de la base usa los mismos limites.
        var items = rows.Items.Select(r =>
        {
            var term = BusinessCalendar.TermDays(valueDate, r.DueDate);
            var reasons = Eligibility.Evaluate(r.Id, r.Status, r.Amount, term);
            return new InvoiceView(r.Id, r.Amount, r.DueDate, r.Status, term, reasons.Count == 0, reasons);
        }).ToList();
        return new InvoiceListView(valueDate, new PageView<InvoiceView>(items, rows.Page, rows.PageSize, rows.TotalItems, rows.TotalPages));
    }

    private static bool? Validate(string? status, string? eligible, int page, int pageSize)
    {
        var fields = new List<FieldError>();
        if (status is not null && !InvoiceStatuses.All.Contains(status))
        {
            fields.Add(new FieldError("status", "INVALID_VALUE", "Estado desconocido."));
        }

        bool? parsed = null;
        if (eligible is not null)
        {
            switch (eligible)
            {
                case "true": parsed = true; break;
                case "false": parsed = false; break;
                default: fields.Add(new FieldError("eligible", "INVALID_VALUE", "Use true o false.")); break;
            }
        }

        if (page < 1)
        {
            fields.Add(new FieldError("page", "OUT_OF_RANGE", "page debe ser 1 o mayor."));
        }

        if (pageSize is < 1 or > 100)
        {
            fields.Add(new FieldError("pageSize", "OUT_OF_RANGE", "pageSize debe estar entre 1 y 100."));
        }

        return fields.Count > 0
            ? throw new ProntoPagoException(ErrorCode.ValidationError, "La solicitud tiene datos inválidos.", fields)
            : parsed;
    }
}