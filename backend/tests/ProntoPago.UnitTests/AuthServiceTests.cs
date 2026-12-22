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

    private static AuthService Service(out FakeTokens tokens)
    {
        tokens = new FakeTokens();
        return new AuthService(new FakeUsers(Single, Mixed, Supplier), new FakeHasher(), tokens, new FakeCorrelation(), NullLogger<AuthService>.Instance);
    }

    private static async Task<ProntoPagoException> Fails(Task task) => await Assert.ThrowsAsync<ProntoPagoException>(() => task);

    [Fact]
    public async Task Login_SingleRole_UsesIt()
    {
        var result = await Service(out _).LoginAsync("operador@demo.test", "good", null, default);

        Assert.Equal("OPERATOR", result.ActiveRole);
        Assert.Equal(["OPERATOR"], result.Roles);
        Assert.Null(result.SupplierId);
    }

    [Fact]
    public async Task Login_MixedWithoutRole_DefaultsToSupplierWithSupplierId()
    {
        var result = await Service(out var tokens).LoginAsync(" Mixto@demo.test ", "good", null, default);

        Assert.Equal("SUPPLIER", result.ActiveRole);
        Assert.Equal("S-001", result.SupplierId);
        Assert.Equal(("U-004", "SUPPLIER", "S-001"), tokens.Last);
    }

    [Fact]
    public async Task Login_MixedAsOperator_IssuesTokenWithoutSupplier()
    {
        var result = await Service(out var tokens).LoginAsync("mixto@demo.test", "good", "OPERATOR", default);

        Assert.Equal("OPERATOR", result.ActiveRole);
        Assert.Null(result.SupplierId);
        Assert.Equal(("U-004", "OPERATOR", null), tokens.Last);
    }

    [Fact]
    public async Task Login_RoleNotAssigned_ThrowsRoleNotAssigned_AndIssuesNothing()
    {
        var error = await Fails(Service(out var tokens).LoginAsync("proveedor1@demo.test", "good", "OPERATOR", default));

        Assert.Equal(ErrorCode.RoleNotAssigned, error.Code);
        Assert.Equal(default, tokens.Last);
    }

    [Theory]
    [InlineData("proveedor1@demo.test", "bad", "ADMIN")]
    [InlineData("nadie@demo.test", "good", "OPERATOR")]
    public async Task Login_BadCredential_IsUnauthenticatedBeforeLookingAtRole(string email, string password, string role)
    {
        var error = await Fails(Service(out _).LoginAsync(email, password, role, default));

        Assert.Equal(ErrorCode.Unauthenticated, error.Code);
    }

    [Fact]
    public async Task Login_UnknownRoleValue_IsValidationError()
    {
        var error = await Fails(Service(out _).LoginAsync("mixto@demo.test", "good", "ADMIN", default));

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