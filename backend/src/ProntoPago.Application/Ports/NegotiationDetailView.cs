namespace ProntoPago.Application.Ports;

public sealed record NegotiationDetailView(NegotiationView Negotiation, IReadOnlyList<TimelineEvent> Timeline);
