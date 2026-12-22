using ProntoPago.Domain.Errors;

namespace ProntoPago.Domain.Invoices;

public static class InvoiceReasons
{
    public const string NotFound = "NOT_FOUND";
    public const string NotAvailable = "INVOICE_NOT_AVAILABLE";
    public const string InActiveNegotiation = "IN_ACTIVE_NEGOTIATION";
    public const string PastDue = "INVOICE_PAST_DUE";
    public const string TermTooShort = "TERM_TOO_SHORT";
    public const string TermTooLong = "TERM_TOO_LONG";
    public const string AmountBelowMinimum = "AMOUNT_BELOW_MINIMUM";
    public const string DuplicateInBatch = "DUPLICATE_IN_BATCH";
}
