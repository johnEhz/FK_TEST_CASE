using ProntoPago.Domain.Calendar;
using ProntoPago.Domain.Finance;
using ProntoPago.Domain.Invoices;
using ProntoPago.Domain.Negotiations;

namespace ProntoPago.UnitTests;

public sealed class PricingTests
{
    // Anexo B (fecha valor 2026-03-02).
    [Theory]
    [InlineData("10000.00", 45, "0.105", "131.25", "50.00", "9818.75")]  // INV-001
    [InlineData("2500.50", 30, "0.09", "18.75", "12.50", "2469.25")]     // INV-002
    [InlineData("200.00", 10, "0.09", "0.50", "2.00", "197.50")]         // INV-004
    [InlineData("1006.00", 30, "0.09", "7.55", "5.03", "993.42")]        // INV-003 (7,545 sube a 7,55)
    public void Price_AnnexBVectors_MatchExactly(string amount, int term, string rate, string discount, string commission, string net)
    {
        var p = PricingCalculator.Price(D(amount), term, D(rate));

        Assert.Equal(D(discount), p.Discount);
        Assert.Equal(D(commission), p.Commission);
        Assert.Equal(D(net), p.Net);
    }

    private static decimal D(string value) => decimal.Parse(value, System.Globalization.CultureInfo.InvariantCulture);

    [Theory]
    [InlineData("0.005", "0.01")]
    [InlineData("0.015", "0.02")]
    [InlineData("0.004", "0.00")]
    [InlineData("2.675", "2.68")]
    [InlineData("7.545", "7.55")]
    public void Round_HalfUp_RoundsMidpointUp(string value, string expected) =>
        Assert.Equal(decimal.Parse(expected, System.Globalization.CultureInfo.InvariantCulture),
            Money.Round(decimal.Parse(value, System.Globalization.CultureInfo.InvariantCulture)));

    [Fact]
    public void Price_DiscountExactlyHalfCent_RoundsUp()
    {
        // 0,40 * 0,09 * 50 / 360 = 0,005 exacto.
        Assert.Equal(0.005m, 0.40m * 0.09m * 50m / 360m);
        Assert.Equal(0.01m, Money.Round(0.40m * 0.09m * 50m / 360m));
    }

    [Fact]
    public void Price_CommissionHalfCent_RoundsUp() =>
        Assert.Equal(50.01m, PricingCalculator.Price(10001.00m, 10, 0.09m).Commission); // 50,005

    [Fact]
    public void Price_SmallAmount_UsesMinimumCommission() =>
        Assert.Equal(2.00m, PricingCalculator.Price(150.00m, 10, 0.09m).Commission);

    [Fact]
    public void Price_NetNotPositive_Throws() =>
        Assert.Throws<InvalidOperationException>(() => PricingCalculator.Price(2.00m, 30, 0.09m));
}

public sealed class RateTableTests
{
    private static readonly RateTable Table = new([
        new(10, 30, 0.09m), new(31, 60, 0.105m), new(61, 90, 0.12m), new(91, 120, 0.135m)]);

    [Theory]
    [InlineData(10, "0.09")]
    [InlineData(30, "0.09")]
    [InlineData(31, "0.105")]
    [InlineData(60, "0.105")]
    [InlineData(61, "0.12")]
    [InlineData(90, "0.12")]
    [InlineData(91, "0.135")]
    [InlineData(120, "0.135")]
    public void RateFor_Boundaries_ReturnsTierRate(int term, string rate) =>
        Assert.Equal(decimal.Parse(rate, System.Globalization.CultureInfo.InvariantCulture), Table.RateFor(term));

    [Theory]
    [InlineData(9)]
    [InlineData(121)]
    public void RateFor_OutsideTiers_ReturnsNull(int term) => Assert.Null(Table.RateFor(term));
}

public sealed class BusinessCalendarTests
{
    private static readonly BusinessCalendar Calendar = new([new DateOnly(2026, 3, 9), new DateOnly(2026, 5, 1)]);

    [Theory]
    [InlineData("2026-03-02", "2026-03-02")] // lunes
    [InlineData("2026-03-06", "2026-03-06")] // viernes
    [InlineData("2026-03-07", "2026-03-10")] // sábado: el lunes 9 es festivo
    [InlineData("2026-03-08", "2026-03-10")] // domingo
    [InlineData("2026-03-09", "2026-03-10")] // festivo
    [InlineData("2026-05-01", "2026-05-04")] // festivo en viernes
    public void ValueDate_NonBusinessDay_MovesToNextBusinessDay(string today, string expected) =>
        Assert.Equal(DateOnly.Parse(expected), Calendar.ValueDate(DateOnly.Parse(today)));

    [Fact]
    public void TermDays_CountsCalendarDays()
    {
        Assert.Equal(45, BusinessCalendar.TermDays(new DateOnly(2026, 3, 2), new DateOnly(2026, 4, 16)));
        Assert.Equal(-3, BusinessCalendar.TermDays(new DateOnly(2026, 3, 2), new DateOnly(2026, 2, 27)));
    }
}

public sealed class EligibilityTests
{
    private static string[] Codes(string status, decimal amount, int term) =>
        Eligibility.Evaluate("INV-X", status, amount, term).Select(r => r.Code).ToArray();

    [Fact]
    public void Evaluate_AllConditionsMet_NoReasons() => Assert.Empty(Codes("AVAILABLE", 100.00m, 10));

    [Theory]
    [InlineData(9, "TERM_TOO_SHORT")]
    [InlineData(-2, "TERM_TOO_SHORT")]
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

public sealed class QuotePolicyTests
{
    private static readonly QuotePolicy Policy = new(TimeSpan.FromMinutes(15));

    [Theory]
    [InlineData("2026-03-02T10:00:00-05:00", "2026-03-02T10:15:00-05:00")]
    [InlineData("2026-03-02T23:44:00-05:00", "2026-03-02T23:59:00-05:00")]
    [InlineData("2026-03-02T23:59:00-05:00", "2026-03-03T00:00:00-05:00")] // a las 23:59 vence en un minuto
    [InlineData("2026-03-02T23:50:00-05:00", "2026-03-03T00:00:00-05:00")] // gana la medianoche
    public void ExpiresAt_IsEarlierOfTtlAndNextLocalMidnight(string created, string expected) =>
        Assert.Equal(DateTimeOffset.Parse(expected), Policy.ExpiresAt(DateTimeOffset.Parse(created)));
}

