using Microsoft.Extensions.Options;
using Microsoft.Extensions.Time.Testing;
using ProntoPago.Application.Idempotency;
using ProntoPago.Infrastructure.Options;
using ProntoPago.Infrastructure.Security;
using ProntoPago.Infrastructure.Time;

namespace ProntoPago.UnitTests;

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
