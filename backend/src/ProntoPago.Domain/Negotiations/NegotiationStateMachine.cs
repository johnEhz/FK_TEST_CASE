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

public sealed record Transition(string Action, string From, string To, string Actor);

/// <summary>
/// RN-13: la única tabla de transiciones. La base aplica cada una con UPDATE condicional sobre el estado de origen.
/// RN-14: efectos sobre cupo y facturas según el estado.
/// </summary>
public static class NegotiationStateMachine
{
    public static readonly IReadOnlyList<Transition> Transitions =
    [
        new(NegotiationActions.Confirm, NegotiationStatuses.Quoted, NegotiationStatuses.Confirmed, "SUPPLIER"),
        new(NegotiationActions.Expire, NegotiationStatuses.Quoted, NegotiationStatuses.Expired, "SYSTEM"),
        new(NegotiationActions.StartDisbursement, NegotiationStatuses.Confirmed, NegotiationStatuses.Disbursing, "SYSTEM"),
        new(NegotiationActions.Cancel, NegotiationStatuses.Confirmed, NegotiationStatuses.Cancelled, "SUPPLIER"),
        new(NegotiationActions.CompleteDisbursement, NegotiationStatuses.Disbursing, NegotiationStatuses.Disbursed, "SYSTEM"),
        new(NegotiationActions.FailDisbursement, NegotiationStatuses.Disbursing, NegotiationStatuses.DisbursementFailed, "SYSTEM"),
        new(NegotiationActions.Retry, NegotiationStatuses.DisbursementFailed, NegotiationStatuses.Disbursing, "OPERATOR"),
        new(NegotiationActions.Close, NegotiationStatuses.DisbursementFailed, NegotiationStatuses.Closed, "OPERATOR"),
    ];

    public static Transition For(string action) => Transitions.Single(t => t.Action == action);

    public static bool IsAllowed(string from, string to) => Transitions.Any(t => t.From == from && t.To == to);

    public static bool IsAllowedFor(string action, string from) => Transitions.Any(t => t.Action == action && t.From == from);

    /// <summary>RN-14: en estos estados el cupo y las facturas siguen reservados.</summary>
    public static bool HoldsReservation(string status) =>
        status is NegotiationStatuses.Confirmed or NegotiationStatuses.Disbursing or NegotiationStatuses.DisbursementFailed;

    public static bool IsFinal(string status) =>
        status is NegotiationStatuses.Disbursed or NegotiationStatuses.Cancelled or NegotiationStatuses.Closed or NegotiationStatuses.Expired;
}

/// <summary>Errores de negocio de las negociaciones. Un recurso ajeno es idéntico a uno inexistente (ES-11).</summary>
public static class NegotiationErrors
{
    public static ProntoPagoException NotFound() =>
        new(ErrorCode.NotFound, "Recurso no encontrado.");

    public static ProntoPagoException QuoteExpired() =>
        new(ErrorCode.QuoteExpired, "La cotización venció. Simule de nuevo.");

    public static ProntoPagoException TransitionNotAllowed(string action, string currentStatus) =>
        new(ErrorCode.TransitionNotAllowed, "La acción no está permitida en el estado actual.",
            context: new Dictionary<string, string> { ["action"] = action, ["currentStatus"] = currentStatus });

    /// <summary>SUP-13: cerrar con pago aplicado o sin confirmar (<paramref name="reason"/> = PAYMENT_APPLIED o PAYMENT_UNCONFIRMED).</summary>
    public static ProntoPagoException CloseBlocked(string currentStatus, string reason) =>
        new(ErrorCode.TransitionNotAllowed, "La acción no está permitida: el pago de la referencia no está descartado.",
            context: new Dictionary<string, string>
            {
                ["action"] = NegotiationActions.Close, ["currentStatus"] = currentStatus, ["reason"] = reason,
            });

    public static ProntoPagoException InsufficientCredit(string scope) =>
        new(ErrorCode.InsufficientCredit, "El cupo disponible no alcanza para confirmar esta negociación.",
            context: new Dictionary<string, string> { ["scope"] = scope });
}
