using ProntoPago.Application.Negotiations;
using ProntoPago.Application.Ports;

namespace ProntoPago.UnitTests;

/// <summary>ADR-024: la proyeccion se calcula en el servidor con los saldos de la base.</summary>
public sealed class CreditImpactServiceTests
{
    private static readonly DateTimeOffset Now = new(2026, 3, 2, 10, 0, 0, TimeSpan.FromHours(-5));

    private static CreditImpactService Service(decimal reserved, decimal used, decimal? supplierLimit, decimal supplierReserved = 0m) =>
        new(new FakeCredit(new PayerCreditData("P-001", "Ancla", 50_000m, reserved, used),
            new SupplierCreditData("S-001", "S", supplierLimit, supplierReserved, 0m)), new FixedClock());

    [Fact]
    public async Task WithoutSupplierLimit_ProjectsOnlyThePayer()
    {
        var impact = await Service(reserved: 10_000m, used: 0m, supplierLimit: null).ForAsync("S-001", 12_000m, default);

        Assert.Equal(Now, impact.AsOf);
        Assert.Equal(12_000m, impact.ToReserve);
        Assert.Equal(new CreditProjectionData(null, 40_000m, 28_000m, 0m), impact.Payer);
        Assert.Equal(0m, impact.Shortfall);
        Assert.Null(impact.Supplier);
        Assert.True(impact.Sufficient);
    }

    [Fact]
    public async Task WithSupplierLimit_ProjectsBothAndLimitIsShown()
    {
        var impact = await Service(0m, 0m, supplierLimit: 20_000m, supplierReserved: 5_000m).ForAsync("S-001", 10_000m, default);

        Assert.Equal(new CreditProjectionData(20_000m, 15_000m, 5_000m, 0m), impact.Supplier);
        Assert.True(impact.Sufficient);
    }

    [Fact]
    public async Task SupplierLimitTooLow_IsNotSufficient_AfterIsZeroAndShortfallSaysHowMuchIsMissing()
    {
        var impact = await Service(0m, 0m, supplierLimit: 8_000m).ForAsync("S-001", 10_000m, default);

        Assert.False(impact.Sufficient);
        Assert.Equal(0m, impact.Supplier!.AvailableAfter);
        Assert.Equal(2_000m, impact.Supplier.Shortfall);
        Assert.Equal(2_000m, impact.Shortfall);
        Assert.Equal(0m, impact.Payer.Shortfall);
        Assert.Equal(40_000m, impact.Payer.AvailableAfter);
    }

    [Fact]
    public async Task PayerTooLow_IsNotSufficient()
    {
        var impact = await Service(reserved: 30_000m, used: 15_000m, supplierLimit: null).ForAsync("S-001", 6_000m, default);

        Assert.False(impact.Sufficient);
        Assert.Equal(0m, impact.Payer.AvailableAfter);
        Assert.Equal(1_000m, impact.Payer.Shortfall);
        Assert.Equal(1_000m, impact.Shortfall);
    }

    [Fact]
    public async Task ExactFit_IsSufficient()
    {
        var impact = await Service(0m, 0m, supplierLimit: 10_000m).ForAsync("S-001", 10_000m, default);

        Assert.True(impact.Sufficient);
        Assert.Equal(0m, impact.Supplier!.AvailableAfter);
    }

    [Fact]
    public async Task ShortfallIsTheLargerOfPayerAndSupplier_ADR028()
    {
        // Pagador libre 40.000 vs 55.000 = falta 15.000; proveedor libre 50.000 = falta 5.000. Gana el mayor.
        var impact = await Service(reserved: 10_000m, used: 0m, supplierLimit: 50_000m).ForAsync("S-001", 55_000m, default);

        Assert.False(impact.Sufficient);
        Assert.Equal(15_000m, impact.Payer.Shortfall);
        Assert.Equal(5_000m, impact.Supplier!.Shortfall);
        Assert.Equal(15_000m, impact.Shortfall);
        Assert.Equal(0m, impact.Payer.AvailableAfter);
    }

    private sealed class FakeCredit(PayerCreditData payer, SupplierCreditData supplier) : ICreditStore
    {
        public Task<PayerCreditData> GetPayerAsync(CancellationToken ct) => Task.FromResult(payer);

        public Task<IReadOnlyList<SupplierCreditData>> GetSuppliersAsync(CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<SupplierCreditData>>([supplier]);

        public Task<SupplierCreditData?> GetSupplierAsync(string supplierId, CancellationToken ct) => Task.FromResult<SupplierCreditData?>(supplier);

        public Task<SupplierCreditData?> SetSupplierLimitAsync(
            string supplierId, decimal? limit, string actor, DateTimeOffset now, string correlationId, CancellationToken ct) =>
            throw new NotSupportedException();
    }

    private sealed class FixedClock : IClock
    {
        public DateTimeOffset Now => CreditImpactServiceTests.Now;

        public DateOnly BusinessDate => DateOnly.FromDateTime(Now.DateTime);
    }
}