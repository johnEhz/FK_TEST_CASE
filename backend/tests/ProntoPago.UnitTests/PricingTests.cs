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
