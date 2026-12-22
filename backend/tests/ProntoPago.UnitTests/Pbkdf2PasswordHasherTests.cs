using Microsoft.Extensions.Options;
using Microsoft.Extensions.Time.Testing;
using ProntoPago.Application.Idempotency;
using ProntoPago.Infrastructure.Options;
using ProntoPago.Infrastructure.Security;
using ProntoPago.Infrastructure.Time;

namespace ProntoPago.UnitTests;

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
