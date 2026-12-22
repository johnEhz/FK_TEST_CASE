using ProntoPago.Domain.Calendar;
using ProntoPago.Domain.Finance;
using ProntoPago.Domain.Invoices;
using ProntoPago.Domain.Negotiations;

namespace ProntoPago.UnitTests;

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
