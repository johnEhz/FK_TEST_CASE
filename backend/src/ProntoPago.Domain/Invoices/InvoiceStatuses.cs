using ProntoPago.Domain.Errors;

namespace ProntoPago.Domain.Invoices;

public static class InvoiceStatuses
{
    public const string Available = "AVAILABLE";
    public const string Reserved = "RESERVED";
    public const string Negotiated = "NEGOTIATED";
    public const string Blocked = "BLOCKED";

    public static readonly IReadOnlySet<string> All = new HashSet<string> { Available, Reserved, Negotiated, Blocked };
}
