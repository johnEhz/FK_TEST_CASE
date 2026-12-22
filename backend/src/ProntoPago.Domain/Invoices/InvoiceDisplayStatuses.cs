namespace ProntoPago.Domain.Invoices;

/// <summary>Valores de displayStatus (ADR-024), con su precedencia en <see cref="InvoiceDisplay"/>.</summary>
public static class InvoiceDisplayStatuses
{
    public const string Negotiated = "NEGOTIATED";
    public const string Reserved = "RESERVED";
    public const string Blocked = "BLOCKED";
    public const string PastDue = "PAST_DUE";
    public const string Eligible = "ELIGIBLE";
    public const string NotEligible = "NOT_ELIGIBLE";

    public static readonly IReadOnlySet<string> All = new HashSet<string> { Negotiated, Reserved, Blocked, PastDue, Eligible, NotEligible };
}
