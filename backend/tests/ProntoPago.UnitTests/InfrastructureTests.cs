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

public sealed class RequestHasherTests
{
    private static string H(string body) => RequestHasher.Hash("POST", "/api/v1/negotiations/simulate", System.Text.Encoding.UTF8.GetBytes(body));

    [Fact]
    public void Hash_KeyOrderAndWhitespace_DoNotMatter() =>
        Assert.Equal(H("{\"a\":1,\"b\":2}"), H("{ \"b\": 2,\n \"a\": 1 }"));

    [Fact]
    public void Hash_InvoiceIdsOrder_DoesNotMatter() =>
        Assert.Equal(H("{\"invoiceIds\":[\"INV-002\",\"INV-001\"]}"), H("{\"invoiceIds\":[\"INV-001\",\"INV-002\"]}"));

    [Fact]
    public void Hash_OtherArrayOrder_Matters() =>
        Assert.NotEqual(H("{\"x\":[1,2]}"), H("{\"x\":[2,1]}"));

    [Fact]
    public void Hash_DifferentContent_Differs()
    {
        Assert.NotEqual(H("{\"invoiceIds\":[\"INV-001\"]}"), H("{\"invoiceIds\":[\"INV-002\"]}"));
        Assert.NotEqual(
            RequestHasher.Hash("POST", "/api/v1/negotiations/1/confirm", []),
            RequestHasher.Hash("POST", "/api/v1/negotiations/2/confirm", []));
    }

    [Fact]
    public void Hash_NotJson_DoesNotThrow() => Assert.NotEmpty(H("not json"));
}

public sealed class Pbkdf2PasswordHasherTests
{
    private readonly Pbkdf2PasswordHasher _hasher =
        new(Microsoft.Extensions.Options.Options.Create(new PasswordHashOptions { Iterations = 1000 }));

    [Fact]
    public void Verify_CorrectPassword_ReturnsTrue() =>
        Assert.True(_hasher.Verify("secret-pass", _hasher.Hash("secret-pass")));

    [Fact]
    public void Verify_WrongPassword_ReturnsFalse() =>
        Assert.False(_hasher.Verify("other", _hasher.Hash("secret-pass")));

    [Fact]
    public void Verify_NullHash_ReturnsFalse() =>
        Assert.False(_hasher.Verify("secret-pass", null));

    [Fact]
    public void Hash_SamePasswordTwice_UsesDifferentSalt() =>
        Assert.NotEqual(_hasher.Hash("secret-pass"), _hasher.Hash("secret-pass"));
}

public sealed class AuthOptionsValidatorTests
{
    [Theory]
    [InlineData(null, false)]
    [InlineData("short", false)]
    [InlineData("0123456789012345678901234567890", false)]
    [InlineData("01234567890123456789012345678901", true)]
    public void Validate_KeyLength_RequiresAtLeast32Bytes(string? key, bool valid) =>
        Assert.Equal(valid, new AuthOptionsValidator().Validate(null, new AuthOptions { SigningKey = key }).Succeeded);
}

