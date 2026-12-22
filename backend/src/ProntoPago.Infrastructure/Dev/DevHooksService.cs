using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using ProntoPago.Application.Ports;
using ProntoPago.Domain.Negotiations;
using ProntoPago.Infrastructure.Disbursement;
using ProntoPago.Infrastructure.Options;
using ProntoPago.Infrastructure.Persistence;
using ProntoPago.Infrastructure.Persistence.Entities;
using ProntoPago.Infrastructure.Time;

namespace ProntoPago.Infrastructure.Dev;

/// <summary>Operaciones de los ganchos de desarrollo (ADR-014 punto 10). Solo las expone el controlador /dev.</summary>
public sealed class DevHooksService(
    AppDbContext db, IClock clock, TimeProvider system, WorkerGate gate, IServiceScopeFactory scopes)
{
    /// <summary>Publica de nuevo el mensaje de desembolso del ciclo vigente (ES-09). Nulo si la negociación no existe.</summary>
    public async Task<string?> RepublishAsync(string negotiationId, string correlationId, CancellationToken ct)
    {
        var cycle = await db.Negotiations.AsNoTracking().Where(n => n.Id == negotiationId)
            .Select(n => (int?)n.DisbursementCycle).FirstOrDefaultAsync(ct);
        if (cycle is null or 0)
        {
            return null;
        }

        var now = system.GetUtcNow().ToUnixTimeMilliseconds();
        var messageId = Guid.NewGuid().ToString("N");
        db.Outbox.Add(new OutboxMessageEntity
        {
            MessageId = messageId, Type = "DISBURSE", NegotiationId = negotiationId, Cycle = cycle.Value, Attempt = 0,
            Status = "PENDING", AvailableAt = now, CorrelationId = correlationId, CreatedAt = now,
        });
        await db.SaveChangesAsync(ct);
        db.ChangeTracker.Clear();
        return messageId;
    }

    public void SetClock(ClockMode mode, DateTimeOffset instant) => ((BusinessClock)clock).Set(mode, instant);

    /// <summary>
    /// R-01: pausa el trabajador, recrea la base (EnsureDeleted y migraciones), siembra el Anexo A y fija el reloj de referencia.
    /// No toca los triggers de auditoría de una base viva: la base nueva los trae de la migración.
    /// </summary>
    public async Task ResetAsync(CancellationToken ct)
    {
        await gate.Lock.WaitAsync(ct);
        try
        {
            await db.Database.EnsureDeletedAsync(ct);
            using var scope = scopes.CreateScope();
            await scope.ServiceProvider.GetRequiredService<DatabaseSeeder>().MigrateAndSeedAsync(ct);
            SetClock(ClockMode.Frozen, DateTimeOffset.Parse(ClockOptions.ReferenceInstant, System.Globalization.CultureInfo.InvariantCulture));
        }
        finally
        {
            gate.Lock.Release();
        }
    }
}