using Microsoft.Extensions.Logging.Abstractions;
using ProntoPago.Application.Auth;
using ProntoPago.Application.Ports;
using ProntoPago.Domain.Errors;

namespace ProntoPago.UnitTests;

public sealed class AuthServiceTests
{
    private static readonly UserRecord Single = new("U-003", "operador@demo.test", "Operador", "ok", ["OPERATOR"], null);
    private static readonly UserRecord Mixed = new("U-004", "mixto@demo.test", "Mixto", "ok", ["SUPPLIER", "OPERATOR"], "S-001");
    private static readonly UserRecord Supplier = new("U-001", "proveedor1@demo.test", "P1", "ok", ["SUPPLIER"], "S-001");

    private static AuthService Service(out FakeTokens tokens, ILoginRateLimiter? limiter = null)
    {
        tokens = new FakeTokens();
        return new AuthService(new FakeUsers(Single, Mixed, Supplier), new FakeHasher(), tokens, limiter ?? new FakeLimiter(), new FakeCorrelation(),
            NullLogger<AuthService>.Instance);
    }

    private static async Task<ProntoPagoException> Fails(Task task) => await Assert.ThrowsAsync<ProntoPagoException>(() => task);

    [Fact]
    public async Task Login_SingleRole_UsesIt()
    {
        var result = await Service(out _).LoginAsync("operador@demo.test", "good", null, null, default);

        Assert.Equal("OPERATOR", result.ActiveRole);
        Assert.Equal(["OPERATOR"], result.Roles);
        Assert.Null(result.SupplierId);
    }

    [Fact]
    public async Task Login_MixedWithoutRole_DefaultsToSupplierWithSupplierId()
    {
        var result = await Service(out var tokens).LoginAsync(" Mixto@demo.test ", "good", null, null, default);

        Assert.Equal("SUPPLIER", result.ActiveRole);
        Assert.Equal("S-001", result.SupplierId);
        Assert.Equal(("U-004", "SUPPLIER", "S-001"), tokens.Last);
    }

    [Fact]
    public async Task Login_MixedAsOperator_IssuesTokenWithoutSupplier()
    {
        var result = await Service(out var tokens).LoginAsync("mixto@demo.test", "good", "OPERATOR", null, default);

        Assert.Equal("OPERATOR", result.ActiveRole);
        Assert.Null(result.SupplierId);
        Assert.Equal(("U-004", "OPERATOR", null), tokens.Last);
    }

    [Fact]
    public async Task Login_RoleNotAssigned_ThrowsRoleNotAssigned_AndIssuesNothing()
    {
        var error = await Fails(Service(out var tokens).LoginAsync("proveedor1@demo.test", "good", "OPERATOR", null, default));

        Assert.Equal(ErrorCode.RoleNotAssigned, error.Code);
        Assert.Equal(default, tokens.Last);
    }

    [Theory]
    [InlineData("proveedor1@demo.test", "bad", "ADMIN")]
    [InlineData("nadie@demo.test", "good", "OPERATOR")]
    public async Task Login_BadCredential_IsUnauthenticatedBeforeLookingAtRole(string email, string password, string role)
    {
        var error = await Fails(Service(out _).LoginAsync(email, password, role, null, default));

        Assert.Equal(ErrorCode.Unauthenticated, error.Code);
    }

    [Fact]
    public async Task Login_UnknownRoleValue_IsValidationError()
    {
        var error = await Fails(Service(out _).LoginAsync("mixto@demo.test", "good", "ADMIN", null, default));

        Assert.Equal(ErrorCode.ValidationError, error.Code);
    }

    [Fact]
    public async Task SwitchRole_ToOtherAssignedRole_IssuesNewToken()
    {
        var result = await Service(out var tokens).SwitchRoleAsync("U-004", "SUPPLIER", "OPERATOR", default);

        Assert.Equal("OPERATOR", result.ActiveRole);
        Assert.Equal(["SUPPLIER", "OPERATOR"], result.Roles);
        Assert.Equal(("U-004", "OPERATOR", null), tokens.Last);
    }

    [Fact]
    public async Task SwitchRole_NotAssignedOrUnknownUser_Fails()
    {
        var service = Service(out _);

        Assert.Equal(ErrorCode.RoleNotAssigned, (await Fails(service.SwitchRoleAsync("U-001", "SUPPLIER", "OPERATOR", default))).Code);
        Assert.Equal(ErrorCode.Unauthenticated, (await Fails(service.SwitchRoleAsync("U-999", "SUPPLIER", "SUPPLIER", default))).Code);
    }

    [Fact]
    public async Task Login_UnknownEmailAndWrongPassword_GiveTheSameError_AndBothVerifyAHash()
    {
        var hasher = new CountingHasher();
        var service = new AuthService(new FakeUsers(Supplier), hasher, new FakeTokens(), new FakeLimiter(), new FakeCorrelation(), NullLogger<AuthService>.Instance);

        var unknown = await Fails(service.LoginAsync("nadie@demo.test", "good", null, "1.1.1.1", default));
        var wrong = await Fails(service.LoginAsync("proveedor1@demo.test", "bad", null, "1.1.1.1", default));

        Assert.Equal((unknown.Code, unknown.Message), (wrong.Code, wrong.Message));
        Assert.Equal(ErrorCode.Unauthenticated, unknown.Code);
        Assert.Equal(2, hasher.Verifications); // el mismo costo de hash con o sin usuario
    }

    [Fact]
    public async Task Login_OverTheLimit_ThrowsTooManyAttemptsWithRetryAfter_BeforeTouchingTheDatabase()
    {
        var limiter = new FakeLimiter { RetryAfter = 42 };

        var error = await Fails(Service(out var tokens, limiter).LoginAsync("Proveedor1@demo.test ", "good", null, "9.9.9.9", default));

        Assert.Equal(ErrorCode.TooManyAttempts, error.Code);
        Assert.Equal(42, error.RetryAfterSeconds);
        Assert.Equal(("9.9.9.9", "proveedor1@demo.test"), limiter.LastHit); // correo normalizado
        Assert.Equal(default, tokens.Last);
    }

    [Theory]
    [InlineData("proveedor1@demo.test", "p***@demo.test")]
    [InlineData("a@b.co", "a***@b.co")]
    [InlineData("sin-arroba", "***")]
    [InlineData("@demo.test", "***")]
    public void MaskEmail_KeepsFirstCharacterAndDomain(string email, string expected) => Assert.Equal(expected, AuthService.MaskEmail(email));

    private sealed class FakeLimiter : ILoginRateLimiter
    {
        public int? RetryAfter { get; init; }

        public (string Ip, string Email) LastHit { get; private set; }

        public int? Hit(string ip, string normalizedEmail)
        {
            LastHit = (ip, normalizedEmail);
            return RetryAfter;
        }
    }

    private sealed class CountingHasher : IPasswordHasher
    {
        public int Verifications { get; private set; }

        public string Hash(string password) => password;

        public bool Verify(string password, string? hash)
        {
            Verifications++;
            return password == "good" && hash is not null;
        }
    }

    private sealed class FakeUsers(params UserRecord[] all) : IUserStore
    {
        public Task<UserRecord?> FindByEmailAsync(string email, CancellationToken ct) => Task.FromResult(all.FirstOrDefault(u => u.Email == email));

        public Task<UserRecord?> FindByIdAsync(string userId, CancellationToken ct) => Task.FromResult(all.FirstOrDefault(u => u.Id == userId));

        public Task<IReadOnlyList<UserRecord>> ListAsync(CancellationToken ct) => Task.FromResult<IReadOnlyList<UserRecord>>(all);
    }

    private sealed class FakeHasher : IPasswordHasher
    {
        public string Hash(string password) => password;

        public bool Verify(string password, string? hash) => password == "good" && hash is not null;
    }

    private sealed class FakeTokens : ITokenIssuer
    {
        public (string UserId, string Role, string? SupplierId) Last { get; private set; }

        public IssuedToken Issue(string userId, string role, string? supplierId)
        {
            Last = (userId, role, supplierId);
            return new IssuedToken("jwt", DateTimeOffset.UnixEpoch);
        }
    }

    private sealed class FakeCorrelation : ICorrelationContext
    {
        public string Id => "corr-1";
    }
}