using ProntoPago.Domain.Errors;

namespace ProntoPago.Domain.Invoices;

/// <summary>RN-08. Devuelve un motivo por condición incumplida, en el orden de precedencia de errors.md.</summary>
public static class Eligibility
{
    public static List<InvoiceError> Evaluate(string invoiceId, string status, decimal amount, int termDays)
    {
        var reasons = new List<InvoiceError>();
        if (status is InvoiceStatuses.Blocked or InvoiceStatuses.Negotiated)
        {
            reasons.Add(new(invoiceId, InvoiceReasons.NotAvailable, "La factura no está disponible."));
        }
        else if (status == InvoiceStatuses.Reserved)
        {
            reasons.Add(new(invoiceId, InvoiceReasons.InActiveNegotiation, "La factura está en una negociación activa."));
        }

        // Vencida (dueDate < valueDate, plazo negativo): se informa como vencida y no como plazo corto. Sigue sin ser elegible (RN-08).
        if (termDays < 0)
        {
            reasons.Add(new(invoiceId, InvoiceReasons.PastDue, "La factura ya venció."));
        }
        else if (termDays < BusinessLimits.MinTermDays)
        {
            reasons.Add(new(invoiceId, InvoiceReasons.TermTooShort, "El plazo es menor a 10 días."));
        }
        else if (termDays > BusinessLimits.MaxTermDays)
        {
            reasons.Add(new(invoiceId, InvoiceReasons.TermTooLong, "El plazo es mayor a 120 días."));
        }

        if (amount < BusinessLimits.MinAmount)
        {
            reasons.Add(new(invoiceId, InvoiceReasons.AmountBelowMinimum, "El valor es menor a 100,00."));
        }

        return reasons;
    }
}
