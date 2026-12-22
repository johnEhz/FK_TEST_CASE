using Microsoft.EntityFrameworkCore;
using Npgsql;
using ProntoPago.Application.Ports;
using ProntoPago.Infrastructure.Persistence;
using ProntoPago.Infrastructure.Persistence.Entities;

namespace ProntoPago.Infrastructure.Treasury;

/// <summary>
/// Tesorería simulada (ADR-017). Registro propio <c>treasury_payments</c> con referencia única: pagar dos veces con la
/// misma referencia devuelve el pago existente (RN-15). El modo vive en dev_settings.
/// </summary>
public sealed class SimulatedTreasuryGateway(AppDbContext db, DevSettings settings, TimeProvider system) : ITreasuryGateway
{
    public async Task<PaymentResult> PayAsync(string reference, string negotiationId, string supplierId, decimal amount, CancellationToken ct)
    {
        var current = await settings.GetTreasuryAsync(ct);
        if (await ExistsAsync(reference, ct))
        {
            return PaymentResult.Paid; // idempotente por referencia
        }

        switch (current.Mode)
        {
            case "PERMANENT_REJECTION":
                return PaymentResult.Rejected;
            case "TRANSIENT_ERROR" when await RegisterTransientFailureAsync(reference, current.TransientFailures, ct):
                throw new TreasuryTransientException("Error temporal de tesorería.");
        }

        await InsertAsync(reference, negotiationId, supplierId, amount, ct);
        if (current.Mode == "TIMEOUT_AFTER_SUCCESS")
        {
            throw new TreasuryTimeoutException("Tesorería ejecutó el pago y no respondió.");
        }

        return PaymentResult.Paid;
    }

    public async Task<PaymentStatus> GetPaymentAsync(string reference, CancellationToken ct) =>
        await ExistsAsync(reference, ct) ? PaymentStatus.Paid : PaymentStatus.NotFound;

    public async Task<IReadOnlyList<TreasuryPaymentRecord>> ListAsync(CancellationToken ct)
    {
        var rows = await db.TreasuryPayments.AsNoTracking().OrderBy(p => p.ExecutedAt).ThenBy(p => p.Reference).ToListAsync(ct);
        return rows.Select(r => new TreasuryPaymentRecord(r.Reference, r.NegotiationId, r.SupplierId, r.Amount,
            DateTimeOffset.FromUnixTimeMilliseconds(r.ExecutedAt))).ToList();
    }

    private Task<bool> ExistsAsync(string reference, CancellationToken ct) =>
        db.TreasuryPayments.AsNoTracking().AnyAsync(p => p.Reference == reference, ct);

    /// <summary>Contador atómico por referencia: verdadero mientras queden fallas por simular.</summary>
    private async Task<bool> RegisterTransientFailureAsync(string reference, int limit, CancellationToken ct)
    {
        if (!await db.TreasuryAttempts.AnyAsync(a => a.Reference == reference, ct))
        {
            try
            {
                db.TreasuryAttempts.Add(new TreasuryAttemptEntity { Reference = reference });
                await db.SaveChangesAsync(ct);
            }
            catch (DbUpdateException ex) when (ex.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
            {
                // otra instancia lo creó primero
            }
            finally
            {
                db.ChangeTracker.Clear();
            }
        }

        var updated = await db.TreasuryAttempts.Where(a => a.Reference == reference && a.Failures < limit)
            .ExecuteUpdateAsync(s => s.SetProperty(a => a.Failures, a => a.Failures + 1), ct);
        return updated == 1;
    }

    private async Task InsertAsync(string reference, string negotiationId, string supplierId, decimal amount, CancellationToken ct)
    {
        try
        {
            db.TreasuryPayments.Add(new TreasuryPaymentEntity
            {
                Reference = reference,
                NegotiationId = negotiationId,
                SupplierId = supplierId,
                Amount = amount,
                ExecutedAt = system.GetUtcNow().ToUnixTimeMilliseconds(),
            });
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            // M-01 (REV-BE-4): solo 23505 cuenta como exito; cualquier otro error sube y el procesador lo trata como intento fallido.
            // La referencia ya estaba registrada (carrera entre instancias): el pago existente es el único.
        }
        finally
        {
            db.ChangeTracker.Clear();
        }
    }
}