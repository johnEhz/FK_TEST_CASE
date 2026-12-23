using ProntoPago.Domain.Invoices;

namespace ProntoPago.UnitTests;

/// <summary>ADR-024: precedencia NEGOTIATED, RESERVED, BLOCKED, PAST_DUE, ELIGIBLE, NOT_ELIGIBLE.</summary>
public sealed class InvoiceDisplayTests
{
    private static readonly DateOnly Value = new(2026, 3, 2);

    private static string Display(string status, DateOnly due, decimal amount = 500m) => InvoiceDisplay.Compute(status, due, Value, amount);

    [Theory]
    [InlineData("NEGOTIATED", "NEGOTIATED")]
    [InlineData("RESERVED", "RESERVED")]
    [InlineData("BLOCKED", "BLOCKED")]
    public void NotAvailable_NeverShowsPastDue_EvenWhenDueDateHasPassed(string status, string expected) =>
        Assert.Equal(expected, Display(status, Value.AddDays(-30)));

    [Theory]
    [InlineData(-1, "PAST_DUE")]
    [InlineData(0, "NOT_ELIGIBLE")] // plazo 0 no es vencida (ADR-023)
    [InlineData(9, "NOT_ELIGIBLE")]
    [InlineData(10, "ELIGIBLE")]
    [InlineData(120, "ELIGIBLE")]
    [InlineData(121, "NOT_ELIGIBLE")]
    public void Available_DependsOnTerm(int term, string expected) => Assert.Equal(expected, Display("AVAILABLE", Value.AddDays(term)));

    [Theory]
    [InlineData("99.99", "NOT_ELIGIBLE")]
    [InlineData("100.00", "ELIGIBLE")]
    public void Available_DependsOnMinimumAmount(string amount, string expected) =>
        Assert.Equal(expected, Display("AVAILABLE", Value.AddDays(30), decimal.Parse(amount, System.Globalization.CultureInfo.InvariantCulture)));

    [Fact]
    public void PastDue_WinsOverSmallAmount() => Assert.Equal("PAST_DUE", Display("AVAILABLE", Value.AddDays(-5), 50m));

    [Fact]
    public void Eligible_AgreesWithEligibilityEvaluate()
    {
        foreach (var term in new[] { -3, 0, 9, 10, 50, 120, 121 })
        {
            foreach (var amount in new[] { 99.99m, 100m })
            {
                var due = Value.AddDays(term);
                var eligible = Eligibility.Evaluate("X", "AVAILABLE", amount, term).Count == 0;
                Assert.Equal(eligible, Display("AVAILABLE", due, amount) == "ELIGIBLE");
            }
        }
    }
}