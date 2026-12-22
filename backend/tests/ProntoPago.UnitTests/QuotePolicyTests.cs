using ProntoPago.Domain.Calendar;
using ProntoPago.Domain.Finance;
using ProntoPago.Domain.Invoices;
using ProntoPago.Domain.Negotiations;

namespace ProntoPago.UnitTests;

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
