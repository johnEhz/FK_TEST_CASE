using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using ProntoPago.Application.Ports;
using ProntoPago.Infrastructure.Options;
using ProntoPago.Infrastructure.Persistence;
using ProntoPago.Infrastructure.Treasury;

namespace ProntoPago.IntegrationTests;

public sealed class TreasuryGatewayTests : IDisposable
{
    private readonly TestApp _app = new();

    public void Dispose() => _app.Dispose();

    private AppDbContext NewContext(bool failOnSave)
    {
        var builder = new DbContextOptionsBuilder<AppDbContext>().UseNpgsql(_app.ConnectionString);
        if (failOnSave)
        {
            builder.AddInterceptors(new ThrowingSaveInterceptor());
        }

        return new AppDbContext(builder.Options);
    }

    private static SimulatedTreasuryGateway Gateway(AppDbContext db) =>
        new(db, new DevSettings(db, Options.Create(new TreasuryOptions())), TimeProvider.System);

    [Fact]
    public async Task PayAsync_SaveFailsWithNonUniqueError_ThrowsAndDoesNotReturnPaid()
    {
        await using var db = NewContext(failOnSave: true);
        var reference = "PAY-" + Guid.NewGuid().ToString("N");

        await Assert.ThrowsAsync<DbUpdateException>(() =>
            Gateway(db).PayAsync(reference, "N-1", "S-001", 100.00m, CancellationToken.None));

        await using var check = NewContext(failOnSave: false);
        Assert.Equal(PaymentStatus.NotFound, await Gateway(check).GetPaymentAsync(reference, CancellationToken.None));
    }

    [Fact]
    public async Task PayAsync_SameReferenceTwice_ReturnsPaidAndRecordsOnce()
    {
        await using var db = NewContext(failOnSave: false);
        var reference = "PAY-" + Guid.NewGuid().ToString("N");
        var gateway = Gateway(db);

        Assert.Equal(PaymentResult.Paid, await gateway.PayAsync(reference, "N-1", "S-001", 100.00m, CancellationToken.None));
        Assert.Equal(PaymentResult.Paid, await gateway.PayAsync(reference, "N-1", "S-001", 100.00m, CancellationToken.None));

        Assert.Single(await gateway.ListAsync(CancellationToken.None));
    }
}
