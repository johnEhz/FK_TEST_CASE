using ProntoPago.Domain.Errors;

namespace ProntoPago.Domain.Negotiations;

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
