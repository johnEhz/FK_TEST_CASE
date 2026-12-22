using ProntoPago.Infrastructure.Persistence.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using ProntoPago.Application.Ports;
using ProntoPago.Domain.Invoices;
using ProntoPago.Domain.Negotiations;
using ProntoPago.Infrastructure.Options;
using ProntoPago.Infrastructure.Persistence;

namespace ProntoPago.Infrastructure.Disbursement;

/// <summary>
/// Consumidor del outbox (ADR-007, ADR-008, ADR-009). Un mensaje = un intento de pago. La espera entre intentos vive en
/// <c>outbox.available_at</c>, nunca en memoria. Nunca paga sin consultar antes la referencia (RN-17), verifica el estado
/// de la negociación antes de pagar aunque el mensaje tenga arrendamiento (B-04) y nunca mantiene una transacción
/// abierta durante una llamada a tesorería.
/// </summary>
public sealed class DisbursementProcessor(
    AppDbContext db, ITreasuryGateway treasury, IClock clock, TimeProvider system,
    IOptions<WorkerOptions> workerOptions, IOptions<TreasuryOptions> treasuryOptions, ILogger<DisbursementProcessor> logger)
{
    private const string Pending = "PENDING";
    private const string Done = "DONE";
    private const string Payer = "PAYER";
    private const string SupplierScope = "SUPPLIER";
    private const string SystemActor = "SYSTEM";

    private readonly WorkerOptions _worker = workerOptions.Value;
    private readonly TreasuryOptions _treasury = treasuryOptions.Value;

    private sealed record MessageRow(long Id, string MessageId, string NegotiationId, int Cycle, int Attempt, string CorrelationId, long? LeaseUntil);

    private sealed record NegotiationData(
        string Id, string Status, string SupplierId, int Cycle, string? Reference, decimal TotalAmount, decimal TotalNet);

    private sealed record Event(
        string Kind, string? From, string? To, string? Outcome, int? Attempt, string Note,
        string? Scope = null, string? Movement = null, decimal? Amount = null);

    /// <summary>Toma y procesa un mensaje. Falso si no había ninguno disponible.</summary>
    public async Task<bool> RunOnceAsync(string workerId, CancellationToken ct)
    {
        var nowMs = system.GetUtcNow().ToUnixTimeMilliseconds();
        var delayMs = _worker.InitialDelaySeconds * 1000L;

        // Primero lo que ya está en DISBURSING (resolver lo ambiguo antes que lo nuevo, ADR-009 punto 4).
        var candidates = await (
            from o in db.Outbox.AsNoTracking()
            join n in db.Negotiations.AsNoTracking() on o.NegotiationId equals n.Id
            where o.Status == Pending && o.Type == "DISBURSE" && o.AvailableAt <= nowMs
                  && (o.LeaseUntil == null || o.LeaseUntil < nowMs)
                  && (o.Attempt > 0 || o.CreatedAt + delayMs <= nowMs)
                  && !db.Outbox.Any(x => x.NegotiationId == o.NegotiationId && x.Id != o.Id && x.Status == Pending && x.LeaseUntil > nowMs)
            orderby n.Status == NegotiationStatuses.Disbursing descending, o.Id
            select new MessageRow(o.Id, o.MessageId, o.NegotiationId, o.Cycle, o.Attempt, o.CorrelationId, o.LeaseUntil))
            .Take(5).ToListAsync(ct);

        foreach (var message in candidates)
        {
            var leaseUntil = nowMs + _worker.LeaseSeconds * 1000L;
            var won = await db.Outbox
                .Where(o => o.Id == message.Id && o.Status == Pending && o.AvailableAt <= nowMs && (o.LeaseUntil == null || o.LeaseUntil < nowMs))
                .ExecuteUpdateAsync(s => s.SetProperty(o => o.LeaseOwner, workerId).SetProperty(o => o.LeaseUntil, leaseUntil), ct);
            if (won != 1)
            {
                continue; // otra instancia lo tomó
            }

            // Un error inesperado deja el arrendamiento puesto: vence y otro sondeo retoma el mensaje (ADR-009).
            await ProcessAsync(message, resumed: message.LeaseUntil is not null, ct);
            return true;
        }

        return false;
    }

    private async Task ProcessAsync(MessageRow message, bool resumed, CancellationToken ct)
    {
        var n = await ReadNegotiationAsync(message.NegotiationId, ct);
        if (n is null || n.Cycle != message.Cycle || !await IsPrimaryAsync(message, ct)
            || n.Status is not (NegotiationStatuses.Confirmed or NegotiationStatuses.Disbursing))
        {
            // ES-09 y B-04: duplicado, ciclo viejo, cancelada o ya resuelta. No paga ni cambia estado; solo logs.
            logger.LogInformation("Mensaje {MessageId} ignorado: negociación {NegotiationId} en {Status}, ciclo {Cycle}",
                message.MessageId, message.NegotiationId, n?.Status, message.Cycle);
            await MarkDoneAsync(message.Id, ct);
            return;
        }

        var events = new List<Event>();
        if (n.Status == NegotiationStatuses.Confirmed)
        {
            if (!await StartAsync(n, message.CorrelationId, ct))
            {
                await MarkDoneAsync(message.Id, ct); // cancelada o tomada por otra instancia
                return;
            }
        }
        else if (resumed)
        {
            events.Add(new Event("RESUMED_AFTER_RESTART", null, null, null, message.Attempt + 1, "Desembolso retomado tras reinicio"));
        }

        var attempt = message.Attempt + 1;
        var reference = n.Reference ?? throw new InvalidOperationException("La negociación no tiene referencia de pago.");
        var pending = await HasUnresolvedAmbiguityAsync(n.Id, ct);

        // 1. Consultar antes de pagar (RN-17).
        PaymentStatus known;
        try
        {
            known = await CallAsync(t => treasury.GetPaymentAsync(reference, t), ct);
        }
        catch (TreasuryTimeoutException)
        {
            events.Add(new Event("TREASURY_QUERY", null, null, "TIMEOUT", attempt, "Tesorería no respondió a la consulta. Resultado desconocido"));
            await EndAttemptAsync(message, n, attempt, events, unconfirmed: true, ct);
            return;
        }

        if (known == PaymentStatus.Paid)
        {
            events.Add(pending
                ? new Event("AMBIGUITY_RESOLVED", null, null, "PAID", attempt, "La consulta por referencia confirmó el pago. No se pagó de nuevo")
                : new Event("TREASURY_QUERY", null, null, "PAID", attempt, "La referencia ya figuraba pagada. No se pagó de nuevo"));
            await CompleteAsync(message, n, events, ct);
            return;
        }

        if (pending)
        {
            events.Add(new Event("AMBIGUITY_RESOLVED", null, null, "NOT_FOUND", attempt, "La consulta por referencia no encontró el pago"));
        }

        // 2. B-04: el estado se verifica de nuevo justo antes de pagar. Una cancelación no paga.
        var current = await ReadNegotiationAsync(n.Id, ct);
        if (current is null || current.Status != NegotiationStatuses.Disbursing || current.Cycle != message.Cycle)
        {
            logger.LogInformation("Negociación {NegotiationId} dejó de estar en DISBURSING antes de pagar: no se paga", n.Id);
            await MarkDoneAsync(message.Id, ct);
            return;
        }

        // 3. Pagar. El monto es el neto cotizado (RN-07, RN-11).
        try
        {
            var result = await CallAsync(t => treasury.PayAsync(reference, n.Id, n.SupplierId, n.TotalNet, t), ct);
            if (result == PaymentResult.Rejected)
            {
                events.Add(new Event("PAYMENT_ATTEMPT", null, null, "REJECTED", attempt, "Tesorería rechazó el pago de forma definitiva"));
                await FailCycleAsync(message, n, events, unconfirmed: false, ct); // RN-16: sin reintento
                return;
            }

            events.Add(new Event("PAYMENT_ATTEMPT", null, null, "OK", attempt, "Pago ejecutado por tesorería"));
            await CompleteAsync(message, n, events, ct);
        }
        catch (TreasuryTransientException)
        {
            events.Add(new Event("PAYMENT_ATTEMPT", null, null, "TRANSIENT_ERROR", attempt, "Error temporal de tesorería"));
            await EndAttemptAsync(message, n, attempt, events, unconfirmed: false, ct);
        }
        catch (TreasuryTimeoutException)
        {
            events.Add(new Event("PAYMENT_ATTEMPT", null, null, "TIMEOUT", attempt, "Tesorería no respondió. Resultado desconocido"));
            events.Add(new Event("AMBIGUITY_DETECTED", null, null, "TIMEOUT", attempt, "Se consulta la referencia antes de reintentar"));
            await ResolveAmbiguityAsync(message, n, attempt, events, reference, ct);
        }
    }

    private async Task ResolveAmbiguityAsync(
        MessageRow message, NegotiationData n, int attempt, List<Event> events, string reference, CancellationToken ct)
    {
        try
        {
            var status = await CallAsync(t => treasury.GetPaymentAsync(reference, t), ct);
            if (status == PaymentStatus.Paid)
            {
                events.Add(new Event("AMBIGUITY_RESOLVED", null, null, "PAID", attempt, "La consulta por referencia confirmó el pago. No se pagó de nuevo"));
                await CompleteAsync(message, n, events, ct);
                return;
            }

            events.Add(new Event("AMBIGUITY_RESOLVED", null, null, "NOT_FOUND", attempt, "La consulta por referencia no encontró el pago"));
            await EndAttemptAsync(message, n, attempt, events, unconfirmed: false, ct);
        }
        catch (TreasuryTimeoutException)
        {
            events.Add(new Event("TREASURY_QUERY", null, null, "TIMEOUT", attempt, "Tesorería no respondió a la consulta. Resultado desconocido"));
            await EndAttemptAsync(message, n, attempt, events, unconfirmed: true, ct);
        }
    }

    // ---------------------------------------------------------------- llamadas a tesorería

    /// <summary>ADR-007 punto 8: cada llamada tiene tiempo máximo; al agotarse el resultado es desconocido.</summary>
    private async Task<T> CallAsync<T>(Func<CancellationToken, Task<T>> call, CancellationToken ct)
    {
        var timeout = TimeSpan.FromSeconds(_treasury.CallTimeoutSeconds);
        using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        cts.CancelAfter(timeout);
        try
        {
            return await call(cts.Token).WaitAsync(timeout, ct);
        }
        catch (TimeoutException)
        {
            throw new TreasuryTimeoutException("Tiempo de espera agotado.");
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            throw new TreasuryTimeoutException("Tiempo de espera agotado.");
        }
    }

    // ---------------------------------------------------------------- fin de intento, de ciclo y éxito

    private async Task EndAttemptAsync(
        MessageRow message, NegotiationData n, int attempt, List<Event> events, bool unconfirmed, CancellationToken ct)
    {
        if (attempt >= _treasury.MaxAttemptsPerCycle)
        {
            await FailCycleAsync(message, n, events, unconfirmed, ct);
            return;
        }

        var backoff = _treasury.BackoffSeconds;
        var wait = backoff.Count == 0 ? 1 : backoff[Math.Min(attempt - 1, backoff.Count - 1)];
        var availableAt = system.GetUtcNow().AddSeconds(wait).ToUnixTimeMilliseconds();
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        await AppendAsync(n, events, message.CorrelationId, ct);
        await db.Outbox.Where(o => o.Id == message.Id).ExecuteUpdateAsync(s => s
            .SetProperty(o => o.Attempt, attempt).SetProperty(o => o.AvailableAt, availableAt)
            .SetProperty(o => o.LeaseOwner, (string?)null).SetProperty(o => o.LeaseUntil, (long?)null), ct);
        await tx.CommitAsync(ct);
    }

    private async Task FailCycleAsync(MessageRow message, NegotiationData n, List<Event> events, bool unconfirmed, CancellationToken ct)
    {
        var t = NegotiationStateMachine.For(NegotiationActions.FailDisbursement);
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var changed = await db.Negotiations.Where(x => x.Id == n.Id && x.Status == t.From)
            .ExecuteUpdateAsync(s => s.SetProperty(x => x.Status, t.To).SetProperty(x => x.Version, x => x.Version + 1)
                .SetProperty(x => x.PaymentUnconfirmed, unconfirmed), ct);
        if (changed != 1)
        {
            await tx.RollbackAsync(ct);
            await MarkDoneAsync(message.Id, ct);
            return;
        }

        events.Add(new Event("STATE_CHANGE", t.From, t.To, null, null, unconfirmed
            ? "Desembolso fallido. El resultado del último pago sigue sin confirmar"
            : "Desembolso fallido"));
        await AppendAsync(n, events, message.CorrelationId, ct);
        await MarkDoneAsync(message.Id, ct);
        await tx.CommitAsync(ct);
    }

    /// <summary>ADR-008 punto 10: estado, cupo, facturas, auditoría y mensaje en una sola transacción.</summary>
    private async Task CompleteAsync(MessageRow message, NegotiationData n, List<Event> events, CancellationToken ct)
    {
        var t = NegotiationStateMachine.For(NegotiationActions.CompleteDisbursement);
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var changed = await db.Negotiations.Where(x => x.Id == n.Id && x.Status == t.From)
            .ExecuteUpdateAsync(s => s.SetProperty(x => x.Status, t.To).SetProperty(x => x.Version, x => x.Version + 1), ct);
        if (changed != 1)
        {
            await tx.RollbackAsync(ct);
            await MarkDoneAsync(message.Id, ct);
            return;
        }

        var count = await db.NegotiationItems.CountAsync(i => i.NegotiationId == n.Id, ct);
        var invoices = await db.Invoices.Where(i => i.NegotiationId == n.Id && i.Status == InvoiceStatuses.Reserved)
            .ExecuteUpdateAsync(s => s.SetProperty(i => i.Status, InvoiceStatuses.Negotiated), ct);

        var payerId = await db.Suppliers.AsNoTracking().Where(s => s.Id == n.SupplierId).Select(s => s.PayerId).FirstAsync(ct);
        var cents = decimal.ToInt64(n.TotalAmount * 100m);
        var payer = await db.Payers.Where(p => p.Id == payerId && p.ReservedCents >= cents)
            .ExecuteUpdateAsync(s => s.SetProperty(p => p.ReservedCents, p => p.ReservedCents - cents).SetProperty(p => p.UsedCents, p => p.UsedCents + cents), ct);
        var supplier = await db.Suppliers.Where(s => s.Id == n.SupplierId && s.ReservedCents >= cents)
            .ExecuteUpdateAsync(s => s.SetProperty(x => x.ReservedCents, x => x.ReservedCents - cents).SetProperty(x => x.UsedCents, x => x.UsedCents + cents), ct);
        var hasLimit = await db.Suppliers.AsNoTracking().AnyAsync(s => s.Id == n.SupplierId && s.LimitCents != null, ct);
        // shortcut: un cierre inconsistente revierte y reintenta cada ciclo sin estado de salida (B-01, REV-BE-4); el pago no se repite
        // porque la consulta previa devuelve Paid. Mejorar con un detector de negociaciones atascadas en DISBURSING.
        if (invoices != count || payer != 1 || supplier != 1)
        {
            throw new InvalidOperationException($"Cierre de desembolso inconsistente en {n.Id}: facturas {invoices}/{count}, pagador {payer}, proveedor {supplier}.");
        }

        events.Add(new Event("STATE_CHANGE", t.From, t.To, null, null, "Desembolsada"));
        events.Add(new Event("CREDIT_MOVEMENT", null, null, null, null, "Cupo del pagador utilizado", Payer, "USE", n.TotalAmount));
        if (hasLimit) // B-05: sin límite propio el movimiento del proveedor es ruido
        {
            events.Add(new Event("CREDIT_MOVEMENT", null, null, null, null, "Cupo del proveedor utilizado", SupplierScope, "USE", n.TotalAmount));
        }
        await AppendAsync(n, events, message.CorrelationId, ct);
        await MarkDoneAsync(message.Id, ct);
        await tx.CommitAsync(ct);
    }

    private async Task<bool> StartAsync(NegotiationData n, string correlationId, CancellationToken ct)
    {
        var t = NegotiationStateMachine.For(NegotiationActions.StartDisbursement);
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var changed = await db.Negotiations.Where(x => x.Id == n.Id && x.Status == t.From)
            .ExecuteUpdateAsync(s => s.SetProperty(x => x.Status, t.To).SetProperty(x => x.Version, x => x.Version + 1), ct);
        if (changed != 1)
        {
            await tx.RollbackAsync(ct);
            return false;
        }

        await AppendAsync(n, [new Event("STATE_CHANGE", t.From, t.To, null, null, "Desembolso iniciado")], correlationId, ct);
        await tx.CommitAsync(ct);
        return true;
    }

    // ---------------------------------------------------------------- lecturas y utilidades

    private Task<NegotiationData?> ReadNegotiationAsync(string id, CancellationToken ct) =>
        db.Negotiations.AsNoTracking().Where(n => n.Id == id)
            .Select(n => new NegotiationData(n.Id, n.Status, n.SupplierId, n.DisbursementCycle, n.PaymentReference, n.TotalAmount, n.TotalNet))
            .FirstOrDefaultAsync(ct);

    // Un mensaje repetido del mismo ciclo (republicado) se ignora mientras el original siga pendiente.
    private async Task<bool> IsPrimaryAsync(MessageRow message, CancellationToken ct) =>
        !await db.Outbox.AsNoTracking().AnyAsync(o => o.NegotiationId == message.NegotiationId && o.Cycle == message.Cycle
            && o.Status == Pending && o.Id < message.Id, ct);

    private async Task<bool> HasUnresolvedAmbiguityAsync(string negotiationId, CancellationToken ct)
    {
        var last = await db.AuditLog.AsNoTracking()
            .Where(a => a.NegotiationId == negotiationId && (a.Kind == "AMBIGUITY_DETECTED" || a.Kind == "AMBIGUITY_RESOLVED"))
            .OrderByDescending(a => a.Id).Select(a => a.Kind).FirstOrDefaultAsync(ct);
        return last == "AMBIGUITY_DETECTED";
    }

    private Task<int> MarkDoneAsync(long id, CancellationToken ct) =>
        db.Outbox.Where(o => o.Id == id).ExecuteUpdateAsync(s => s
            .SetProperty(o => o.Status, Done).SetProperty(o => o.LeaseOwner, (string?)null).SetProperty(o => o.LeaseUntil, (long?)null), ct);

    private async Task AppendAsync(NegotiationData n, IReadOnlyList<Event> events, string correlationId, CancellationToken ct)
    {
        var occurred = clock.Now.ToUnixTimeMilliseconds();
        foreach (var e in events)
        {
            db.AuditLog.Add(new AuditLogEntity
            {
                NegotiationId = n.Id,
                SupplierId = n.SupplierId,
                Kind = e.Kind,
                FromStatus = e.From,
                ToStatus = e.To,
                Actor = SystemActor,
                OccurredAt = occurred,
                CreditScope = e.Scope,
                CreditMovement = e.Movement,
                Amount = e.Amount,
                Attempt = e.Attempt,
                Outcome = e.Outcome,
                Note = e.Note,
                CorrelationId = correlationId,
            });
        }

        await db.SaveChangesAsync(ct);
        db.ChangeTracker.Clear();
    }
}
