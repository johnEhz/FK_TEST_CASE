namespace ProntoPago.Domain.Invoices;

/// <summary>
/// ADR-024: un solo estado visible por factura. Precedencia: NEGOTIATED, RESERVED, BLOCKED, PAST_DUE, ELIGIBLE, NOT_ELIGIBLE.
/// El filtro SQL de EfInvoiceStore es este mismo predicado; una prueba de paridad exige que ambos coincidan.
/// </summary>
public static class InvoiceDisplay
{
    public static string Compute(string status, DateOnly dueDate, DateOnly valueDate, decimal amount)
    {
        switch (status)
        {
            case InvoiceStatuses.Negotiated: return InvoiceDisplayStatuses.Negotiated;
            case InvoiceStatuses.Reserved: return InvoiceDisplayStatuses.Reserved;
            case InvoiceStatuses.Blocked: return InvoiceDisplayStatuses.Blocked;
        }

        // AVAILABLE. Un vencimiento igual a la fecha valor (plazo 0) no es PAST_DUE (ADR-023).
        if (dueDate < valueDate)
        {
            return InvoiceDisplayStatuses.PastDue;
        }

        var term = dueDate.DayNumber - valueDate.DayNumber;
        var eligible = term is >= BusinessLimits.MinTermDays and <= BusinessLimits.MaxTermDays && amount >= BusinessLimits.MinAmount;
        return eligible ? InvoiceDisplayStatuses.Eligible : InvoiceDisplayStatuses.NotEligible;
    }
}
