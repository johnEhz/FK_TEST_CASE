using ProntoPago.Application.Negotiations;
using ProntoPago.Application.Ports;
using ProntoPago.Domain.Calendar;
using ProntoPago.Domain.Errors;
using ProntoPago.Domain.Invoices;

namespace ProntoPago.Application.Invoices;

/// <summary>
/// ADR-027: lectura sin efectos del resumen de una seleccion de facturas. No reserva (RN-10), no escribe nada.
/// Reutiliza Eligibility (RN-08) y CreditImpactService (ADR-024).
/// </summary>
public sealed class InvoiceSelectionService(
    IInvoiceStore invoices, CreditImpactService creditImpact, IClock clock, BusinessCalendar calendar)
{
    public async Task<InvoiceSelectionView> SummarizeAsync(string supplierId, IReadOnlyList<string?>? requestedIds, CancellationToken ct)
    {
        var ids = Validate(requestedIds);
        var found = (await invoices.FindBySupplierAsync(supplierId, ids, ct)).ToDictionary(i => i.Id, StringComparer.Ordinal);

        // ES-11: ajeno e inexistente dan el mismo 404, sin decir cual id fallo ni devolver datos parciales.
        if (ids.Any(id => !found.ContainsKey(id)))
        {
            throw new ProntoPagoException(ErrorCode.NotFound, "Recurso no encontrado.");
        }

        var valueDate = calendar.ValueDate(clock.BusinessDate);
        var items = ids.Select(id =>
        {
            var inv = found[id];
            var term = BusinessCalendar.TermDays(valueDate, inv.DueDate);
            var reasons = Eligibility.Evaluate(id, inv.Status, inv.Amount, term);
            return new InvoiceSelectionItemView(id, inv.DueDate, term, inv.Amount, reasons.Count == 0, reasons);
        }).ToList();

        var total = items.Sum(i => i.Amount);
        var impact = await creditImpact.ForAsync(supplierId, total, ct);
        return new InvoiceSelectionView(items.Count, total, items.Min(i => i.TermDays), items.Max(i => i.TermDays), items, impact);
    }

    private static List<string> Validate(IReadOnlyList<string?>? ids)
    {
        const string message = "La solicitud tiene datos inválidos.";
        if (ids is null || ids.Count == 0)
        {
            throw new ProntoPagoException(ErrorCode.ValidationError, message,
                [new FieldError("invoiceIds", "REQUIRED", "Envíe al menos un id de factura.")]);
        }

        if (ids.Any(string.IsNullOrWhiteSpace))
        {
            throw new ProntoPagoException(ErrorCode.ValidationError, message,
                [new FieldError("invoiceIds", "REQUIRED", "Ningún id de factura puede estar vacío.")]);
        }

        if (ids.Count > BusinessLimits.MaxBatch)
        {
            throw new ProntoPagoException(ErrorCode.ValidationError, message,
                [new FieldError("invoiceIds", "OUT_OF_RANGE", "Debe enviar entre 1 y 50 facturas.")]);
        }

        var clean = ids.Select(i => i!.Trim()).ToList();
        if (clean.Distinct(StringComparer.Ordinal).Count() != clean.Count)
        {
            throw new ProntoPagoException(ErrorCode.ValidationError, message,
                [new FieldError("invoiceIds", "DUPLICATE", "Hay ids de factura repetidos.")]);
        }

        return clean;
    }
}