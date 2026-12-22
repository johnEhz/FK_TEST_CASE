using ProntoPago.Domain.Errors;

namespace ProntoPago.Domain.Negotiations;

public static class NegotiationStatuses
{
    public const string Quoted = "QUOTED";
    public const string Confirmed = "CONFIRMED";
    public const string Cancelled = "CANCELLED";
    public const string Expired = "EXPIRED";
    public const string Disbursing = "DISBURSING";
    public const string Disbursed = "DISBURSED";
    public const string DisbursementFailed = "DISBURSEMENT_FAILED";
    public const string Closed = "CLOSED";

    public static readonly IReadOnlyList<string> All =
        [Quoted, Confirmed, Cancelled, Expired, Disbursing, Disbursed, DisbursementFailed, Closed];
}
