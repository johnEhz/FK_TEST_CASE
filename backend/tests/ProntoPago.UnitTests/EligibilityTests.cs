using ProntoPago.Domain.Calendar;
using ProntoPago.Domain.Finance;
using ProntoPago.Domain.Invoices;
using ProntoPago.Domain.Negotiations;

namespace ProntoPago.UnitTests;

public sealed class EligibilityTests
{
    private static string[] Codes(string status, decimal amount, int term) =>
        Eligibility.Evaluate("INV-X", status, amount, term).Select(r => r.Code).ToArray();

    [Fact]
    public void Evaluate_AllConditionsMet_NoReasons() => Assert.Empty(Codes("AVAILABLE", 100.00m, 10));

    [Theory]
    [InlineData(9, "TERM_TOO_SHORT")]
    [InlineData(0, "TERM_TOO_SHORT")]
    [InlineData(-1, "INVOICE_PAST_DUE")]
    [InlineData(-2, "INVOICE_PAST_DUE")]
    [InlineData(121, "TERM_TOO_LONG")]
    public void Evaluate_TermOutOfRange_ReportsReason(int term, string code) =>
        Assert.Equal([code], Codes("AVAILABLE", 500m, term));

    [Fact]
    public void Evaluate_TermBoundaries_AreEligible()
    {
        Assert.Empty(Codes("AVAILABLE", 500m, 10));
        Assert.Empty(Codes("AVAILABLE", 500m, 120));
    }

    [Fact]
    public void Evaluate_PastDue_ReplacesTermTooShortButKeepsOtherReasons()
    {
        var reasons = Eligibility.Evaluate("INV-X", "AVAILABLE", 50m, -3);

        Assert.Equal(["INVOICE_PAST_DUE", "AMOUNT_BELOW_MINIMUM"], reasons.Select(r => r.Code));
        Assert.Equal("La factura ya venció.", reasons[0].Message);
    }

    [Fact]
    public void Evaluate_AmountBelowMinimum_ReportsReason()
    {
        Assert.Equal(["AMOUNT_BELOW_MINIMUM"], Codes("AVAILABLE", 99.99m, 30));
        Assert.Empty(Codes("AVAILABLE", 100.00m, 30));
    }

    [Theory]
    [InlineData("BLOCKED", "INVOICE_NOT_AVAILABLE")]
    [InlineData("NEGOTIATED", "INVOICE_NOT_AVAILABLE")]
    [InlineData("RESERVED", "IN_ACTIVE_NEGOTIATION")]
    public void Evaluate_Status_ReportsReason(string status, string code) =>
        Assert.Equal([code], Codes(status, 500m, 30));

    [Fact]
    public void Evaluate_SeveralFailures_OneElementPerReasonInPrecedenceOrder() =>
        Assert.Equal(["INVOICE_NOT_AVAILABLE", "TERM_TOO_SHORT", "AMOUNT_BELOW_MINIMUM"], Codes("BLOCKED", 50m, 3));
}
