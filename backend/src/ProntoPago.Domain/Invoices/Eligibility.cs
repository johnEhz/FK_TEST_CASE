using ProntoPago.Domain.Errors;

namespace ProntoPago.Domain.Invoices;

public static class InvoiceStatuses
{
    public const string Available = "AVAILABLE";
    public const string Reserved = "RESERVED";
    public const string Negotiated = "NEGOTIATED";
    public const string Blocked = "BLOCKED";
}

public static class InvoiceReasons
{
    public const string NotFound = "NOT_FOUND";
    public const string NotAvailable = "INVOICE_NOT_AVAILABLE";
    public const string InActiveNegotiation = "IN_ACTIVE_NEGOTIATION";
    public const string TermTooShort = "TERM_TOO_SHORT";
    public const string TermTooLong = "TERM_TOO_LONG";
    public const string AmountBelowMinimum = "AMOUNT_BELOW_MINIMUM";
    public const string DuplicateInBatch = "DUPLICATE_IN_BATCH";
}

public static class BusinessLimits
{
    public const int MinTermDays = 10;
    public const int MaxTermDays = 120;
    public const decimal MinAmount = 100.00m;
    public const int MinBatch = 1;
    public const int MaxBatch = 50;
}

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

        if (termDays < BusinessLimits.MinTermDays)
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
