using Microsoft.Extensions.Options;
using Microsoft.Extensions.Time.Testing;
using ProntoPago.Application.Idempotency;
using ProntoPago.Infrastructure.Options;
using ProntoPago.Infrastructure.Security;
using ProntoPago.Infrastructure.Time;

namespace ProntoPago.UnitTests;

public sealed class BusinessClockTests
{
    private static BusinessClock Create(FakeTimeProvider fake, ClockMode mode) =>
        new(fake, Microsoft.Extensions.Options.Options.Create(new ClockOptions { Mode = mode }),
            Microsoft.Extensions.Options.Options.Create(new BusinessOptions()));

    [Fact]
    public void Now_Frozen_ReturnsReferenceInstantInBusinessOffset()
    {
        var clock = Create(new FakeTimeProvider(DateTimeOffset.Parse("2030-01-01T00:00:00Z")), ClockMode.Frozen);

        Assert.Equal(DateTimeOffset.Parse("2026-03-02T10:00:00-05:00"), clock.Now);
        Assert.Equal(TimeSpan.FromHours(-5), clock.Now.Offset);
        Assert.Equal(new DateOnly(2026, 3, 2), clock.BusinessDate);
    }

    [Fact]
    public void Now_Running_AdvancesFromReferenceInstant()
    {
        var fake = new FakeTimeProvider(DateTimeOffset.Parse("2030-01-01T00:00:00Z"));
        var clock = Create(fake, ClockMode.Running);

        fake.Advance(TimeSpan.FromMinutes(16));

        Assert.Equal(DateTimeOffset.Parse("2026-03-02T10:16:00-05:00"), clock.Now);
    }

    [Fact]
    public void BusinessDate_System_UsesLocalDayNotUtc()
    {
        // 02:00 UTC del 3 de marzo son las 21:00 del 2 de marzo en UTC-5 (AC-007).
        var clock = Create(new FakeTimeProvider(DateTimeOffset.Parse("2026-03-03T02:00:00Z")), ClockMode.System);

        Assert.Equal(new DateOnly(2026, 3, 2), clock.BusinessDate);
    }

    [Fact]
    public void BusinessDate_System_ChangesAtMidnightLocal()
    {
        var clock = Create(new FakeTimeProvider(DateTimeOffset.Parse("2026-03-03T04:59:59Z")), ClockMode.System);
        Assert.Equal(new DateOnly(2026, 3, 2), clock.BusinessDate);

        var next = Create(new FakeTimeProvider(DateTimeOffset.Parse("2026-03-03T05:00:00Z")), ClockMode.System);
        Assert.Equal(new DateOnly(2026, 3, 3), next.BusinessDate);
    }
}
