using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using ProntoPago.Infrastructure.Options;
using ProntoPago.Infrastructure.Persistence.Entities;

namespace ProntoPago.Infrastructure.Persistence;

/// <summary>Estado de los ganchos de desarrollo en dev_settings (ADR-004 punto 10): lo ven todas las instancias.</summary>
public sealed class DevSettings(AppDbContext db, IOptions<TreasuryOptions> options)
{
    public const string ModeKey = "treasury.mode";
    public const string FailuresKey = "treasury.transientFailures";

    public static readonly IReadOnlyList<string> Modes = ["OK", "TRANSIENT_ERROR", "TIMEOUT_AFTER_SUCCESS", "PERMANENT_REJECTION"];

    public async Task<TreasurySettings> GetTreasuryAsync(CancellationToken ct)
    {
        var mode = await ReadAsync(ModeKey, ct);
        var failures = await ReadAsync(FailuresKey, ct);
        return new TreasurySettings(mode ?? options.Value.Mode,
            failures is null ? options.Value.TransientFailures : int.Parse(failures, CultureInfo.InvariantCulture));
    }

    public async Task SetTreasuryAsync(string mode, int failures, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        await WriteAsync(ModeKey, mode, ct);
        await WriteAsync(FailuresKey, failures.ToString(CultureInfo.InvariantCulture), ct);
        await tx.CommitAsync(ct);
    }

    private Task<string?> ReadAsync(string key, CancellationToken ct) =>
        db.DevSettings.AsNoTracking().Where(s => s.Key == key).Select(s => (string?)s.Value).FirstOrDefaultAsync(ct);

    private async Task WriteAsync(string key, string value, CancellationToken ct)
    {
        var updated = await db.DevSettings.Where(s => s.Key == key).ExecuteUpdateAsync(s => s.SetProperty(x => x.Value, value), ct);
        if (updated == 0)
        {
            db.DevSettings.Add(new DevSettingEntity { Key = key, Value = value });
            await db.SaveChangesAsync(ct);
            db.ChangeTracker.Clear();
        }
    }
}