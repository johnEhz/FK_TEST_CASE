using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using ProntoPago.Application.Ports;
using ProntoPago.Domain.Negotiations;
using ProntoPago.Infrastructure.Disbursement;
using ProntoPago.Infrastructure.Options;
using ProntoPago.Infrastructure.Persistence;
using ProntoPago.Infrastructure.Persistence.Entities;
using ProntoPago.Infrastructure.Time;
using ProntoPago.Infrastructure.Treasury;
using ProntoPago.Domain.Errors;

namespace ProntoPago.Infrastructure.Dev;

/// <summary>Operaciones de los ganchos de desarrollo (ADR-014 punto 10). Solo las expone el controlador /dev.</summary>
public sealed class DevHooksService(
    AppDbContext db, DevSettings settings, SimulatedTreasuryGateway treasury, IClock clock, TimeProvider system, WorkerGate gate, IServiceScopeFactory scopes,
    ICorrelationContext correlation)
{
    /// <summary>Publica de nuevo el mensaje de desembolso del ciclo vigente (ES-09). Devuelve el id del mensaje o NOT_FOUND.</summary>
    public async Task<string> RepublishAsync(string rawNegotiationId, CancellationToken ct)
    {
        var negotiationId = Guid.TryParse(rawNegotiationId, out var guid) ? guid.ToString("D") : null;
        var cycle = negotiationId is null ? null : await db.Negotiations.AsNoTracking().Where(n => n.Id == negotiationId)
            .Select(n => (int?)n.DisbursementCycle).FirstOrDefaultAsync(ct);
        if (negotiationId is null || cycle is null or 0)
        {
            throw new ProntoPagoException(ErrorCode.NotFound, "Recurso no encontrado.");
        }

        var now = system.GetUtcNow().ToUnixTimeMilliseconds();
        var messageId = Guid.NewGuid();
        db.Outbox.Add(new OutboxMessageEntity
        {
            MessageId = messageId.ToString("N"), Type = "DISBURSE", NegotiationId = negotiationId, Cycle = cycle.Value, Attempt = 0,
            Status = "PENDING", AvailableAt = now, CorrelationId = correlation.Id, CreatedAt = now,
        });
        await db.SaveChangesAsync(ct);
        db.ChangeTracker.Clear();
        return messageId.ToString("D");
    }

    /// <summary>PUT /dev/clock: valida y fija el reloj de negocio.</summary>
    public ClockView ApplyClock(string? rawMode, DateTimeOffset? instant)
    {
        if (!Enum.TryParse<ClockMode>(rawMode, out var mode) || !Enum.IsDefined(mode))
        {
            throw Invalid("mode", "INVALID_VALUE", "Use System, Frozen o Running.");
        }

        if (mode != ClockMode.System && instant is null)
        {
            throw Invalid("instant", "REQUIRED", "instant es obligatorio con Frozen y Running.");
        }

        SetClock(mode, instant ?? clock.Now);
        return new ClockView(mode, clock.Now);
    }

    /// <summary>PUT /dev/treasury: valida y guarda el modo en dev_settings.</summary>
    public async Task<TreasurySettings> ApplyTreasuryAsync(string? mode, int? transientFailures, CancellationToken ct)
    {
        if (mode is null || !DevSettings.Modes.Contains(mode))
        {
            throw Invalid("mode", "INVALID_VALUE", "Use OK, TRANSIENT_ERROR, TIMEOUT_AFTER_SUCCESS o PERMANENT_REJECTION.");
        }

        var failures = transientFailures ?? 2;
        if (failures is < 0 or > 10)
        {
            throw Invalid("transientFailures", "OUT_OF_RANGE", "transientFailures debe estar entre 0 y 10.");
        }

        await settings.SetTreasuryAsync(mode, failures, ct);
        return new TreasurySettings(mode, failures);
    }

    /// <summary>Los instantes salen en el desplazamiento del reloj de negocio.</summary>
    public async Task<IReadOnlyList<TreasuryPaymentRecord>> ListPaymentsAsync(CancellationToken ct) =>
        (await treasury.ListAsync(ct)).Select(p => p with { ExecutedAt = p.ExecutedAt.ToOffset(clock.Now.Offset) }).ToList();

    private static ProntoPagoException Invalid(string field, string code, string message) =>
        new(ErrorCode.ValidationError, "La solicitud tiene datos inválidos.", [new FieldError(field, code, message)]);

    private void SetClock(ClockMode mode, DateTimeOffset instant) => ((BusinessClock)clock).Set(mode, instant);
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