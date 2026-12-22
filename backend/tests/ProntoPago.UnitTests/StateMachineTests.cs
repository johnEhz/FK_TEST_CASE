using ProntoPago.Domain.Negotiations;

namespace ProntoPago.UnitTests;

public sealed class StateMachineTests
{
    [Theory]
    [InlineData("QUOTED", "CONFIRMED")]
    [InlineData("QUOTED", "EXPIRED")]
    [InlineData("CONFIRMED", "DISBURSING")]
    [InlineData("CONFIRMED", "CANCELLED")]
    [InlineData("DISBURSING", "DISBURSED")]
    [InlineData("DISBURSING", "DISBURSEMENT_FAILED")]
    [InlineData("DISBURSEMENT_FAILED", "DISBURSING")]
    [InlineData("DISBURSEMENT_FAILED", "CLOSED")]
    public void IsAllowed_ListedTransitions_ReturnsTrue(string from, string to) =>
        Assert.True(NegotiationStateMachine.IsAllowed(from, to));

    [Fact]
    public void IsAllowed_EveryUnlistedPair_ReturnsFalse()
    {
        var allowed = NegotiationStateMachine.Transitions.Select(t => (t.From, t.To)).ToHashSet();
        var rejected = 0;
        foreach (var from in NegotiationStatuses.All)
        {
            foreach (var to in NegotiationStatuses.All.Where(to => !allowed.Contains((from, to))))
            {
                Assert.False(NegotiationStateMachine.IsAllowed(from, to), $"{from} -> {to}");
                rejected++;
            }
        }

        Assert.Equal(8 * 8 - 8, rejected);
    }

    [Theory]
    [InlineData("CONFIRMED", true)]
    [InlineData("DISBURSING", true)]
    [InlineData("DISBURSEMENT_FAILED", true)]
    [InlineData("QUOTED", false)]
    [InlineData("DISBURSED", false)]
    [InlineData("CANCELLED", false)]
    [InlineData("CLOSED", false)]
    [InlineData("EXPIRED", false)]
    public void HoldsReservation_FollowsRn14(string status, bool holds) =>
        Assert.Equal(holds, NegotiationStateMachine.HoldsReservation(status));

    [Fact]
    public void For_CancelAndConfirm_ReturnTheirTransitions()
    {
        Assert.Equal(("CONFIRMED", "CANCELLED"), (NegotiationStateMachine.For("CANCEL").From, NegotiationStateMachine.For("CANCEL").To));
        Assert.Equal(("QUOTED", "CONFIRMED"), (NegotiationStateMachine.For("CONFIRM").From, NegotiationStateMachine.For("CONFIRM").To));
    }
}
