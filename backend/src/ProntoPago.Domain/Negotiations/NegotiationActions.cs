using ProntoPago.Domain.Errors;

namespace ProntoPago.Domain.Negotiations;

public static class NegotiationActions
{
    public const string Confirm = "CONFIRM";
    public const string Cancel = "CANCEL";
    public const string Retry = "RETRY";
    public const string Close = "CLOSE";
    public const string Expire = "EXPIRE";
    public const string StartDisbursement = "START_DISBURSEMENT";
    public const string CompleteDisbursement = "COMPLETE_DISBURSEMENT";
    public const string FailDisbursement = "FAIL_DISBURSEMENT";
}
