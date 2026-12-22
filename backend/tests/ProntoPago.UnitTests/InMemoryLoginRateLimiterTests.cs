using Microsoft.Extensions.Options;
using Microsoft.Extensions.Time.Testing;
using ProntoPago.Infrastructure.Options;
using ProntoPago.Infrastructure.Security;

namespace ProntoPago.UnitTests;

/// <summary>ADR-024 / SEC-EMAIL: 5 intentos por minuto por IP y por correo, ventana fija, con TimeProvider inyectado.</summary>
public sealed class InMemoryLoginRateLimiterTests
{
    private readonly FakeTimeProvider _time = new(new DateTimeOffset(2026, 3, 2, 10, 0, 0, TimeSpan.Zero));

    private InMemoryLoginRateLimiter Limiter(int limit = 5, int seconds = 60) =>
        new(_time, Options.Create(new LoginRateLimitOptions { PermitLimit = limit, WindowSeconds = seconds }));

    [Fact]
    public void FiveAttempts_Pass_SixthIsBlockedWithRetryAfter()
    {
        var limiter = Limiter();

        for (var i = 0; i < 5; i++)
        {
            Assert.Null(limiter.Hit("1.1.1.1", "a@demo.test"));
        }

        _time.Advance(TimeSpan.FromSeconds(20));
        Assert.Equal(40, limiter.Hit("1.1.1.1", "a@demo.test"));
    }

    [Fact]
    public void SameEmailFromManyIps_IsLimitedByEmail()
    {
        var limiter = Limiter();
        for (var i = 0; i < 5; i++)
        {
            Assert.Null(limiter.Hit($"10.0.0.{i}", "victim@demo.test"));
        }

        Assert.NotNull(limiter.Hit("10.0.0.99", "victim@demo.test"));
    }

    [Fact]
    public void SameIpWithManyEmails_IsLimitedByIp_AlsoForEmailsThatDoNotExist()
    {
        var limiter = Limiter();
        for (var i = 0; i < 5; i++)
        {
            Assert.Null(limiter.Hit("2.2.2.2", $"nadie{i}@demo.test"));
        }

        Assert.NotNull(limiter.Hit("2.2.2.2", "otro@demo.test"));
    }

    [Fact]
    public void WindowReopens_AfterItsLength()
    {
        var limiter = Limiter();
        for (var i = 0; i < 6; i++)
        {
            limiter.Hit("3.3.3.3", "b@demo.test");
        }

        _time.Advance(TimeSpan.FromSeconds(60));

        Assert.Null(limiter.Hit("3.3.3.3", "b@demo.test"));
    }

    [Fact]
    public void OtherIpAndEmail_AreNotAffected()
    {
        var limiter = Limiter();
        for (var i = 0; i < 6; i++)
        {
            limiter.Hit("4.4.4.4", "c@demo.test");
        }

        Assert.Null(limiter.Hit("5.5.5.5", "d@demo.test"));
    }
}