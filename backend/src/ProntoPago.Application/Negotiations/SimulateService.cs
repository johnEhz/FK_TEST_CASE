using ProntoPago.Application.Ports;
using ProntoPago.Domain.Calendar;
using ProntoPago.Domain.Errors;
using ProntoPago.Domain.Finance;
using ProntoPago.Domain.Invoices;
using ProntoPago.Domain.Negotiations;

namespace ProntoPago.Application.Negotiations;

/// <summary>RF-02 / RN-08..RN-10. Simular no reserva cupo ni facturas.</summary>
public sealed class SimulateService(
    IInvoiceStore invoices, INegotiationStore negotiations, IIdempotencyScope idempotency, IClock clock,
    BusinessCalendar calendar, RateTable rates, QuotePolicy policy, ICorrelationContext correlation, IStoredResponseRenderer renderer,
    CreditImpactService creditImpact)
{
    public async Task<Quote> SimulateAsync(
        string supplierId, IReadOnlyList<string?> requestedIds, CancellationToken ct)
    {
        Validate(requestedIds);
        var ids = requestedIds.Select(i => i!).ToList();
        var distinct = ids.Distinct(StringComparer.Ordinal).ToList();

        var now = clock.Now;
        var valueDate = calendar.ValueDate(clock.BusinessDate);
        var found = (await invoices.FindBySupplierAsync(supplierId, distinct, ct)).ToDictionary(i => i.Id, StringComparer.Ordinal);

        // Un elemento por motivo y por factura enviada, en el orden de envío (errors.md, 2.1).
        var errors = new List<InvoiceError>();
        foreach (var id in distinct)
        {
            if (!found.TryGetValue(id, out var inv))
            {
                errors.Add(new InvoiceError(id, InvoiceReasons.NotFound, "La factura no fue encontrada."));
                continue;
            }

            errors.AddRange(Eligibility.Evaluate(id, inv.Status, inv.Amount, BusinessCalendar.TermDays(valueDate, inv.DueDate)));
            if (ids.Count(x => x == id) > 1)
            {
                errors.Add(new InvoiceError(id, InvoiceReasons.DuplicateInBatch, "El id está repetido en el lote."));
            }
        }

        if (errors.Count > 0)
        {
            throw new ProntoPagoException(ErrorCode.InvoicesNotEligible,
                "Una o más facturas no son elegibles. No se creó ninguna negociación.", invoices: errors);
        }

        var items = distinct.Select(id =>
        {
            var inv = found[id];
            var term = BusinessCalendar.TermDays(valueDate, inv.DueDate);
            var rate = rates.RateFor(term) ?? throw new InvalidOperationException($"Sin tasa para el plazo {term}.");
            var p = PricingCalculator.Price(inv.Amount, term, rate);
            return new QuoteItem(id, inv.Amount, term, rate, p.Discount, p.Commission, p.Net);
        }).ToList();

        // RN-01: los totales suman valores ya redondeados.
        var totals = new QuoteTotals(items.Sum(i => i.Amount), items.Sum(i => i.Discount), items.Sum(i => i.Commission), items.Sum(i => i.Net));
        // ADR-024: proyeccion informativa del cupo, leida de la base. No reserva ni rechaza (RN-10); confirmar revalida (RN-11).
        var impact = await creditImpact.ForAsync(supplierId, totals.Amount, ct);
        var quote = new Quote(Guid.NewGuid(), supplierId, valueDate, now, policy.ExpiresAt(now), items, totals, impact);
        // La respuesta se guarda con la clave en la misma transacción que la cotización (ADR-006 punto 6).
        await negotiations.CreateQuoteAsync(quote, $"SUPPLIER:{supplierId}", correlation.Id, async token =>
        {
            var response = renderer.Render(quote); // siempre se renderiza: el cuerpo de la respuesta nunca queda nulo
            if (idempotency.IsActive)
            {
                await idempotency.CompleteAsync(response.Status, response.Body, token);
            }
        }, ct);
        return quote;
    }

    private static void Validate(IReadOnlyList<string?> ids)
    {
        if (ids.Count < BusinessLimits.MinBatch || ids.Count > BusinessLimits.MaxBatch)
        {
            throw new ProntoPagoException(ErrorCode.ValidationError, "La solicitud tiene datos inválidos.",
                [new FieldError("invoiceIds", "OUT_OF_RANGE", "Debe enviar entre 1 y 50 facturas.")]);
        }

        var blank = ids.Select((id, i) => (id, i)).Where(x => string.IsNullOrWhiteSpace(x.id)).ToList();
        if (blank.Count > 0)
        {
            throw new ProntoPagoException(ErrorCode.ValidationError, "La solicitud tiene datos inválidos.",
                blank.Select(x => new FieldError($"invoiceIds[{x.i}]", "REQUIRED", "El id de la factura no puede estar vacío.")).ToList());
        }
    }
}

