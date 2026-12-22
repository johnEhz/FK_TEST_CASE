using ProntoPago.Domain.Calendar;
using ProntoPago.Domain.Finance;
using ProntoPago.Domain.Invoices;
using ProntoPago.Domain.Negotiations;

namespace ProntoPago.UnitTests;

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
