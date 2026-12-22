using ProntoPago.Domain.Errors;

namespace ProntoPago.Domain.Negotiations;

public sealed record Transition(string Action, string From, string To, string Actor);
