using Microsoft.EntityFrameworkCore;
using Npgsql;
using ProntoPago.Application.Ports;
using ProntoPago.Domain.Calendar;
using ProntoPago.Domain.Errors;
using ProntoPago.Domain.Invoices;
using ProntoPago.Domain.Negotiations;
using ProntoPago.Infrastructure.Persistence.Entities;
using ProntoPago.Infrastructure.Persistence.Mappers;

namespace ProntoPago.Infrastructure.Persistence;

/// <summary>
/// Escrituras de negociaciones (ADR-005, ADR-008, ADR-011, ADR-019). Cada operación es una transacción que empieza con una
/// escritura condicional (<c>ExecuteUpdateAsync</c> con <c>Where</c>, nunca leer, comparar y escribir) y comprueba las filas afectadas.
/// </summary>
public sealed class EfNegotiationOperations(AppDbContext db, IClock clock, ITreasuryGateway treasury) : INegotiationOperations
{
    private const int MaxAttempts = 3;
    private const string Payer = "PAYER";
    private const string SupplierScope = "SUPPLIER";
    private const string UniqueViolation = "23505";

    private static bool IsTransient(Exception ex) =>
        Postgres(ex)?.SqlState is "40001" or "40P01"; // serialization_failure o deadlock_detected (ADR-019)

    private static bool IsUniqueViolation(Exception ex) => Postgres(ex)?.SqlState == UniqueViolation;

    private static PostgresException? Postgres(Exception ex) => ex as PostgresException ?? ex.InnerException as PostgresException;

    // ADR-019: reintento ante 40001 y 40P01, máximo 3 veces. Agotado, B-01: 503 con Retry-After para repetir con la misma clave.
    private static async Task<T> Retry<T>(Func<Task<T>> operation, CancellationToken ct)
    {
        for (var attempt = 1; ; attempt++)
        {
            try
            {
                return await operation();
            }
            catch (Exception ex) when (IsTransient(ex))
            {
                if (attempt >= MaxAttempts)
                {
                    throw new ServiceBusyException("Contención en la base de datos. Reintente con la misma clave.", ex);
                }

                await Task.Delay(TimeSpan.FromMilliseconds(50 * attempt), ct);
            }
        }
    }

    // ---------------------------------------------------------------- confirmar (RN-11, RN-12, RN-08, RN-09)

    public Task<NegotiationView> ConfirmAsync(
        ConfirmCommand c, Func<NegotiationView, CancellationToken, Task> beforeCommit, CancellationToken ct) =>
        Retry(() => ConfirmOnceAsync(c, beforeCommit, ct), ct);

    private async Task<NegotiationView> ConfirmOnceAsync(
        ConfirmCommand c, Func<NegotiationView, CancellationToken, Task> beforeCommit, CancellationToken ct)
    {
        var t = NegotiationStateMachine.For(NegotiationActions.Confirm);
        var id = c.Id.ToString("D");
        var nowMs = c.Now.ToUnixTimeMilliseconds();
        var actor = $"SUPPLIER:{c.SupplierId}";
        db.ChangeTracker.Clear();

        await using var tx = await db.Database.BeginTransactionAsync(ct);

        // 1. Primera escritura: transición condicional sobre el estado, la vigencia y la fecha valor de la cotización.
        var changed = await db.Negotiations
            .Where(n => n.Id == id && n.SupplierId == c.SupplierId && n.Status == t.From && n.ExpiresAt > nowMs && n.ValueDate == c.ValueDate)
            .ExecuteUpdateAsync(s => s
                .SetProperty(n => n.Status, t.To).SetProperty(n => n.Version, n => n.Version + 1)
                .SetProperty(n => n.ConfirmedAt, (long?)nowMs).SetProperty(n => n.PaymentReference, c.PaymentReference)
                .SetProperty(n => n.DisbursementCycle, 1), ct);
        if (changed == 0)
        {
            await tx.RollbackAsync(ct);
            throw await DiagnoseConfirmAsync(c, ct);
        }

        var items = await db.NegotiationItems.AsNoTracking().Where(i => i.NegotiationId == id).ToListAsync(ct);
        var total = items.Sum(i => i.Amount); // RN-12: suma del valor de las facturas, no del neto
        var totalCents = ToCents(total);

        // 2. Facturas: reserva condicional con el valor cotizado (RN-08). Todo o nada (RN-09).
        var failed = new List<string>();
        foreach (var item in items.OrderBy(i => i.InvoiceId, StringComparer.Ordinal))
        {
            var amount = item.Amount;
            var invoiceId = item.InvoiceId;
            var reserved = await db.Invoices
                .Where(i => i.Id == invoiceId && i.SupplierId == c.SupplierId && i.Status == InvoiceStatuses.Available && i.Amount == amount)
                .ExecuteUpdateAsync(s => s.SetProperty(i => i.Status, InvoiceStatuses.Reserved).SetProperty(i => i.NegotiationId, id), ct);
            if (reserved != 1)
            {
                failed.Add(invoiceId);
            }
        }

        if (failed.Count > 0)
        {
            throw await NotEligibleAsync(failed, c.SupplierId, c.ValueDate, ct); // la transacción se revierte al salir
        }

        // 3. Cupo del pagador: escritura condicional atómica, sin leer antes el disponible.
        var payerId = await db.Suppliers.AsNoTracking().Where(s => s.Id == c.SupplierId).Select(s => s.PayerId).FirstAsync(ct);
        var payer = await db.Payers
            .Where(p => p.Id == payerId && p.LimitCents - p.ReservedCents - p.UsedCents >= totalCents)
            .ExecuteUpdateAsync(s => s.SetProperty(p => p.ReservedCents, p => p.ReservedCents + totalCents), ct);
        if (payer != 1)
        {
            throw NegotiationErrors.InsufficientCredit(Payer);
        }

        // 4. Límite propio del proveedor (SUP-21), opcional.
        var supplier = await db.Suppliers
            .Where(s => s.Id == c.SupplierId && (s.LimitCents == null || s.LimitCents - s.ReservedCents - s.UsedCents >= totalCents))
            .ExecuteUpdateAsync(s => s.SetProperty(x => x.ReservedCents, x => x.ReservedCents + totalCents), ct);
        if (supplier != 1)
        {
            throw NegotiationErrors.InsufficientCredit(SupplierScope);
        }

        // 5. Ítems activos: el índice único parcial es la segunda barrera de RN-08.
        try
        {
            var active = await db.NegotiationItems.Where(i => i.NegotiationId == id)
                .ExecuteUpdateAsync(s => s.SetProperty(i => i.IsActive, true), ct);
            if (active != items.Count)
            {
                throw new InvalidOperationException($"Se esperaban {items.Count} ítems activos y fueron {active}.");
            }
        }
        catch (Exception ex) when (IsUniqueViolation(ex))
        {
            throw new ProntoPagoException(ErrorCode.InvoicesNotEligible,
                "Una o más facturas no son elegibles. No se creó ninguna negociación.",
                invoices: items.Select(i => new InvoiceError(i.InvoiceId, InvoiceReasons.InActiveNegotiation,
                    "La factura está en una negociación activa.")).ToList());
        }

        // 6. Auditoría (RN-20) y mensaje de desembolso (ADR-007), en la misma transacción.
        var hasLimit = await SupplierHasLimitAsync(c.SupplierId, ct);
        AddAudit(id, c.SupplierId, "STATE_CHANGE", t.From, t.To, actor, nowMs, null, null, null, "Confirmada", c.CorrelationId);
        AddAudit(id, c.SupplierId, "CREDIT_MOVEMENT", null, null, actor, nowMs, Payer, "RESERVE", total, "Cupo del pagador reservado", c.CorrelationId);
        if (hasLimit) // B-05: sin límite propio el movimiento del proveedor es ruido
        {
            AddAudit(id, c.SupplierId, "CREDIT_MOVEMENT", null, null, actor, nowMs, SupplierScope, "RESERVE", total, "Cupo del proveedor reservado", c.CorrelationId);
        }

        var sysMs = c.SystemNow.ToUnixTimeMilliseconds();
        db.Outbox.Add(new OutboxMessageEntity
        {
            MessageId = Guid.NewGuid().ToString("N"), Type = "DISBURSE", NegotiationId = id, Cycle = 1, Attempt = 0,
            Status = "PENDING", AvailableAt = sysMs, CorrelationId = c.CorrelationId, CreatedAt = sysMs,
        });
        await SaveAsync(ct);

        var view = await ReadViewAsync(id, ct);
        await beforeCommit(view, ct); // respuesta idempotente en la misma transacción
        await tx.CommitAsync(ct);
        return view;
    }

    private async Task<ProntoPagoException> DiagnoseConfirmAsync(ConfirmCommand c, CancellationToken ct)
    {
        var id = c.Id.ToString("D");
        var row = await db.Negotiations.AsNoTracking().FirstOrDefaultAsync(n => n.Id == id && n.SupplierId == c.SupplierId, ct);
        if (row is null)
        {
            return NegotiationErrors.NotFound();
        }

        var nowMs = c.Now.ToUnixTimeMilliseconds();
        var quotedButStale = row.Status == NegotiationStatuses.Quoted && (row.ExpiresAt <= nowMs || row.ValueDate != c.ValueDate);
        if (row.Status == NegotiationStatuses.Expired || quotedButStale)
        {
            // ES-12: siempre QUOTE_EXPIRED. Si aún estaba QUOTED, se pasa a EXPIRED (no toca cupo ni facturas).
            if (row.Status == NegotiationStatuses.Quoted)
            {
                try
                {
                    await ExpireAsync([(id, c.SupplierId)], nowMs, force: true, c.CorrelationId, ct);
                }
                catch (ServiceBusyException)
                {
                    // B-02: el estado se corregirá en la próxima consulta; el cliente recibe QUOTE_EXPIRED igualmente.
                }
            }

            return NegotiationErrors.QuoteExpired();
        }

        return NegotiationErrors.TransitionNotAllowed(NegotiationActions.Confirm, row.Status);
    }

    private async Task<ProntoPagoException> NotEligibleAsync(
        IReadOnlyList<string> failed, string supplierId, DateOnly valueDate, CancellationToken ct)
    {
        var rows = await db.Invoices.AsNoTracking().Where(i => i.SupplierId == supplierId && failed.Contains(i.Id)).ToListAsync(ct);
        var errors = new List<InvoiceError>();
        foreach (var invoiceId in failed)
        {
            var row = rows.FirstOrDefault(r => r.Id == invoiceId);
            if (row is null)
            {
                errors.Add(new InvoiceError(invoiceId, InvoiceReasons.NotFound, "La factura no fue encontrada."));
                continue;
            }

            var reasons = Eligibility.Evaluate(invoiceId, row.Status, row.Amount, BusinessCalendar.TermDays(valueDate, row.DueDate));
            if (reasons.Count == 0)
            {
                reasons.Add(new InvoiceError(invoiceId, InvoiceReasons.NotAvailable, "La factura cambió desde la cotización."));
            }

            errors.AddRange(reasons);
        }

        return new ProntoPagoException(ErrorCode.InvoicesNotEligible,
            "Una o más facturas no son elegibles. No se creó ninguna negociación.", invoices: errors);
    }

    // ---------------------------------------------------------------- cancelar (RF-06, RN-14)

    public Task<NegotiationView> CancelAsync(
        CancelCommand c, Func<NegotiationView, CancellationToken, Task> beforeCommit, CancellationToken ct) =>
        Retry(() => CancelOnceAsync(c, beforeCommit, ct), ct);

    private async Task<NegotiationView> CancelOnceAsync(
        CancelCommand c, Func<NegotiationView, CancellationToken, Task> beforeCommit, CancellationToken ct)
    {
        var t = NegotiationStateMachine.For(NegotiationActions.Cancel);
        var id = c.Id.ToString("D");
        var nowMs = c.Now.ToUnixTimeMilliseconds();
        var actor = $"SUPPLIER:{c.SupplierId}";
        db.ChangeTracker.Clear();

        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var changed = await db.Negotiations.Where(n => n.Id == id && n.SupplierId == c.SupplierId && n.Status == t.From)
            .ExecuteUpdateAsync(s => s.SetProperty(n => n.Status, t.To).SetProperty(n => n.Version, n => n.Version + 1), ct);
        if (changed == 0)
        {
            await tx.RollbackAsync(ct);
            var row = await db.Negotiations.AsNoTracking().FirstOrDefaultAsync(n => n.Id == id && n.SupplierId == c.SupplierId, ct);
            throw row is null ? NegotiationErrors.NotFound() : NegotiationErrors.TransitionNotAllowed(NegotiationActions.Cancel, row.Status);
        }

        var total = await ReleaseReservationAsync(id, c.SupplierId, ct);
        await MarkOutboxDoneAsync(id, ct);

        AddAudit(id, c.SupplierId, "STATE_CHANGE", t.From, t.To, actor, nowMs, null, null, null, "Cancelada por el proveedor", c.CorrelationId);
        await AddReleaseAuditAsync(id, c.SupplierId, actor, nowMs, total, c.CorrelationId, ct);
        await SaveAsync(ct);

        var view = await ReadViewAsync(id, ct);
        await beforeCommit(view, ct);
        await tx.CommitAsync(ct);
        return view;
    }

    /// <summary>
    /// Libera facturas, ítems y cupo (RN-14). Cada UPDATE debe afectar las filas esperadas: un 0 aborta la transacción
    /// (ADR-005, conteo de filas obligatorio). Devuelve el valor liberado.
    /// </summary>
    private async Task<decimal> ReleaseReservationAsync(string negotiationId, string supplierId, CancellationToken ct)
    {
        var items = await db.NegotiationItems.AsNoTracking().Where(i => i.NegotiationId == negotiationId).ToListAsync(ct);
        var total = items.Sum(i => i.Amount);
        var totalCents = ToCents(total);
        var invoices = await db.Invoices.Where(i => i.NegotiationId == negotiationId && i.Status == InvoiceStatuses.Reserved)
            .ExecuteUpdateAsync(s => s.SetProperty(i => i.Status, InvoiceStatuses.Available).SetProperty(i => i.NegotiationId, (string?)null), ct);
        Expect(invoices, items.Count, "facturas");
        var deactivated = await db.NegotiationItems.Where(i => i.NegotiationId == negotiationId)
            .ExecuteUpdateAsync(s => s.SetProperty(i => i.IsActive, false), ct);
        Expect(deactivated, items.Count, "ítems");
        var payerId = await db.Suppliers.AsNoTracking().Where(s => s.Id == supplierId).Select(s => s.PayerId).FirstAsync(ct);
        var payer = await db.Payers.Where(p => p.Id == payerId && p.ReservedCents >= totalCents)
            .ExecuteUpdateAsync(s => s.SetProperty(p => p.ReservedCents, p => p.ReservedCents - totalCents), ct);
        Expect(payer, 1, "cupo del pagador");
        var supplier = await db.Suppliers.Where(s => s.Id == supplierId && s.ReservedCents >= totalCents)
            .ExecuteUpdateAsync(s => s.SetProperty(x => x.ReservedCents, x => x.ReservedCents - totalCents), ct);
        Expect(supplier, 1, "cupo del proveedor");
        return total;
    }

    private async Task AddReleaseAuditAsync(string id, string supplierId, string actor, long nowMs, decimal total, string correlationId, CancellationToken ct)
    {
        AddAudit(id, supplierId, "CREDIT_MOVEMENT", null, null, actor, nowMs, Payer, "RELEASE", total, "Cupo del pagador liberado", correlationId);
        if (await SupplierHasLimitAsync(supplierId, ct)) // B-05
        {
            AddAudit(id, supplierId, "CREDIT_MOVEMENT", null, null, actor, nowMs, SupplierScope, "RELEASE", total, "Cupo del proveedor liberado", correlationId);
        }
    }

    private static long ToCents(decimal amount) => decimal.ToInt64(amount * 100m);

    private static void Expect(int actual, int expected, string what)
    {
        if (actual != expected)
        {
            throw new InvalidOperationException($"Liberación inconsistente ({what}): se esperaban {expected} filas y fueron {actual}.");
        }
    }

    private Task<int> MarkOutboxDoneAsync(string negotiationId, CancellationToken ct) =>
        db.Outbox.Where(o => o.NegotiationId == negotiationId && o.Status == "PENDING")
            .ExecuteUpdateAsync(s => s.SetProperty(o => o.Status, "DONE")
                .SetProperty(o => o.LeaseOwner, (string?)null).SetProperty(o => o.LeaseUntil, (long?)null), ct);

    // ---------------------------------------------------------------- reintentar y cerrar (RF-09, ADR-008)

    public Task<NegotiationView> RetryAsync(
        OperatorCommand c, Func<NegotiationView, CancellationToken, Task> beforeCommit, CancellationToken ct) =>
        Retry(() => RetryOnceAsync(c, beforeCommit, ct), ct);

    private async Task<NegotiationView> RetryOnceAsync(
        OperatorCommand c, Func<NegotiationView, CancellationToken, Task> beforeCommit, CancellationToken ct)
    {
        var t = NegotiationStateMachine.For(NegotiationActions.Retry);
        var id = c.Id.ToString("D");
        var nowMs = c.Now.ToUnixTimeMilliseconds();
        var sysMs = c.SystemNow.ToUnixTimeMilliseconds();
        db.ChangeTracker.Clear();

        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var changed = await db.Negotiations.Where(n => n.Id == id && n.Status == t.From)
            .ExecuteUpdateAsync(s => s.SetProperty(n => n.Status, t.To).SetProperty(n => n.Version, n => n.Version + 1)
                .SetProperty(n => n.DisbursementCycle, n => n.DisbursementCycle + 1).SetProperty(n => n.PaymentUnconfirmed, false), ct);
        if (changed == 0)
        {
            await tx.RollbackAsync(ct);
            throw await DiagnoseOperatorAsync(id, NegotiationActions.Retry, ct);
        }

        var current = await db.Negotiations.AsNoTracking().Where(n => n.Id == id)
            .Select(n => new { n.DisbursementCycle, n.SupplierId }).SingleAsync(ct);
        db.Outbox.Add(new OutboxMessageEntity
        {
            MessageId = Guid.NewGuid().ToString("N"), Type = "DISBURSE", NegotiationId = id, Cycle = current.DisbursementCycle, Attempt = 0,
            Status = "PENDING", AvailableAt = sysMs, CorrelationId = c.CorrelationId, CreatedAt = sysMs,
        });
        AddAudit(id, current.SupplierId, "STATE_CHANGE", t.From, t.To, $"OPERATOR:{c.OperatorId}", nowMs, null, null, null,
            $"Reintento del operador (ciclo {current.DisbursementCycle})", c.CorrelationId);
        await SaveAsync(ct);

        var view = await ReadViewAsync(id, ct);
        await beforeCommit(view, ct);
        await tx.CommitAsync(ct);
        return view;
    }

    public Task<NegotiationView> CloseAsync(
        OperatorCommand c, Func<NegotiationView, CancellationToken, Task> beforeCommit, CancellationToken ct) =>
        Retry(() => CloseOnceAsync(c, beforeCommit, ct), ct);

    private async Task<NegotiationView> CloseOnceAsync(
        OperatorCommand c, Func<NegotiationView, CancellationToken, Task> beforeCommit, CancellationToken ct)
    {
        var t = NegotiationStateMachine.For(NegotiationActions.Close);
        var id = c.Id.ToString("D");
        var nowMs = c.Now.ToUnixTimeMilliseconds();
        var actor = $"OPERATOR:{c.OperatorId}";
        db.ChangeTracker.Clear();

        var row = await db.Negotiations.AsNoTracking().FirstOrDefaultAsync(n => n.Id == id, ct);
        if (row is null)
        {
            throw NegotiationErrors.NotFound();
        }

        if (row.Status != t.From)
        {
            throw NegotiationErrors.TransitionNotAllowed(NegotiationActions.Close, row.Status);
        }

        // shortcut: entre esta consulta y el UPDATE condicional un pago tardio de una tesoreria real no se ve (B-02, REV-BE-4);
        // con tesoreria real, reconciliar pagos tardios tras el cierre. Con la simulada no ocurre: el trabajador no corre en DISBURSEMENT_FAILED.
        // SUP-13: se consulta la referencia antes de cerrar y fuera de la transacción (nunca se mantiene abierta en una llamada externa).
        var reference = row.PaymentReference ?? throw new InvalidOperationException("La negociación no tiene referencia de pago.");
        PaymentStatus status;
        try
        {
            using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
            cts.CancelAfter(TimeSpan.FromSeconds(10));
            status = await treasury.GetPaymentAsync(reference, cts.Token);
        }
        catch (Exception ex) when (ex is TreasuryTimeoutException || (ex is OperationCanceledException && !ct.IsCancellationRequested))
        {
            await AuditOnlyAsync(row, actor, nowMs, "TIMEOUT", "Cierre rechazado: tesorería no respondió a la consulta", c.CorrelationId, ct);
            throw NegotiationErrors.CloseBlocked(row.Status, "PAYMENT_UNCONFIRMED");
        }

        if (status == PaymentStatus.Paid)
        {
            await AuditOnlyAsync(row, actor, nowMs, "PAID", "Cierre rechazado: el pago figura ejecutado. Reintente para registrarlo", c.CorrelationId, ct);
            throw NegotiationErrors.CloseBlocked(row.Status, "PAYMENT_APPLIED");
        }

        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var changed = await db.Negotiations.Where(n => n.Id == id && n.Status == t.From)
            .ExecuteUpdateAsync(s => s.SetProperty(n => n.Status, t.To).SetProperty(n => n.Version, n => n.Version + 1), ct);
        if (changed == 0)
        {
            await tx.RollbackAsync(ct);
            throw await DiagnoseOperatorAsync(id, NegotiationActions.Close, ct);
        }

        var total = await ReleaseReservationAsync(id, row.SupplierId, ct);
        await MarkOutboxDoneAsync(id, ct);
        AddAudit(id, row.SupplierId, "TREASURY_QUERY", null, null, actor, nowMs, null, null, null, "Tesorería no tiene pago para la referencia", c.CorrelationId, "NOT_FOUND");
        AddAudit(id, row.SupplierId, "STATE_CHANGE", t.From, t.To, actor, nowMs, null, null, null, "Cerrada por el operador", c.CorrelationId);
        await AddReleaseAuditAsync(id, row.SupplierId, actor, nowMs, total, c.CorrelationId, ct);
        await SaveAsync(ct);

        var view = await ReadViewAsync(id, ct);
        await beforeCommit(view, ct);
        await tx.CommitAsync(ct);
        return view;
    }

    private async Task AuditOnlyAsync(NegotiationEntity row, string actor, long nowMs, string outcome, string note, string correlationId, CancellationToken ct)
    {
        AddAudit(row.Id, row.SupplierId, "TREASURY_QUERY", null, null, actor, nowMs, null, null, null, note, correlationId, outcome);
        await SaveAsync(ct);
    }

    private async Task<ProntoPagoException> DiagnoseOperatorAsync(string id, string action, CancellationToken ct)
    {
        var status = await db.Negotiations.AsNoTracking().Where(n => n.Id == id).Select(n => n.Status).FirstOrDefaultAsync(ct);
        return status is null ? NegotiationErrors.NotFound() : NegotiationErrors.TransitionNotAllowed(action, status);
    }

    // ---------------------------------------------------------------- vencimiento (ADR-011)

    public Task SweepExpiredAsync(DateTimeOffset now, string correlationId, CancellationToken ct) =>
        ExpireDueAsync(now, null, null, correlationId, ct);

    private Task ExpireAsync(IReadOnlyList<(string Id, string SupplierId)> targets, long nowMs, bool force, string correlationId, CancellationToken ct) =>
        Retry(async () =>
        {
            var t = NegotiationStateMachine.For(NegotiationActions.Expire);
            db.ChangeTracker.Clear();
            await using var tx = await db.Database.BeginTransactionAsync(ct);
            foreach (var (id, supplierId) in targets)
            {
                var n = await db.Negotiations.Where(x => x.Id == id && x.Status == t.From && (force || x.ExpiresAt <= nowMs))
                    .ExecuteUpdateAsync(s => s.SetProperty(x => x.Status, t.To).SetProperty(x => x.Version, x => x.Version + 1), ct);
                if (n == 1) // con varias instancias, una fila ya cambiada por otra no se audita dos veces
                {
                    AddAudit(id, supplierId, "STATE_CHANGE", t.From, t.To, "SYSTEM", nowMs, null, null, null, "Cotización vencida", correlationId);
                }
            }

            await SaveAsync(ct);
            await tx.CommitAsync(ct);
            return 0;
        }, ct);

    private async Task ExpireDueAsync(DateTimeOffset now, string? supplierScope, string? id, string correlationId, CancellationToken ct)
    {
        var nowMs = now.ToUnixTimeMilliseconds();
        var due = await db.Negotiations.AsNoTracking()
            .Where(n => n.Status == NegotiationStatuses.Quoted && n.ExpiresAt <= nowMs
                        && (supplierScope == null || n.SupplierId == supplierScope) && (id == null || n.Id == id))
            .Select(n => new { n.Id, n.SupplierId }).ToListAsync(ct);
        if (due.Count > 0)
        {
            await ExpireAsync(due.Select(d => (d.Id, d.SupplierId)).ToList(), nowMs, force: false, correlationId, ct);
        }
    }

    // ---------------------------------------------------------------- consultas (RF-04, RF-05, RF-08)

    public async Task<NegotiationDetailView?> GetAsync(
        string? supplierScope, Guid id, DateTimeOffset now, string correlationId, CancellationToken ct)
    {
        var sid = id.ToString("D");
        await ExpireDueAsync(now, supplierScope, sid, correlationId, ct);
        var visible = await db.Negotiations.AsNoTracking()
            .AnyAsync(n => n.Id == sid && (supplierScope == null || n.SupplierId == supplierScope), ct);
        if (!visible)
        {
            return null; // ajena o inexistente: indistinguible (ES-11)
        }

        var view = await ReadViewAsync(sid, ct);
        var offset = clock.Now.Offset;
        var audit = await db.AuditLog.AsNoTracking().Where(a => a.NegotiationId == sid).OrderBy(a => a.Id).ToListAsync(ct);
        return new NegotiationDetailView(view, audit.Select((a, i) => NegotiationEntityMapper.ToTimelineEvent(a, i + 1, offset)).ToList());
    }

    public async Task<PageView<NegotiationSummary>> ListAsync(
        string? supplierScope, string? status, int page, int pageSize, DateTimeOffset now, string correlationId, CancellationToken ct)
    {
        await ExpireDueAsync(now, supplierScope, null, correlationId, ct);
        var query = db.Negotiations.AsNoTracking()
            .Where(n => (supplierScope == null || n.SupplierId == supplierScope) && (status == null || n.Status == status));
        var totalItems = await query.CountAsync(ct);
        var offset = clock.Now.Offset;
        var rows = await query.OrderByDescending(n => n.CreatedAt).ThenBy(n => n.Id)
            .Skip((page - 1) * pageSize).Take(pageSize)
            .Select(n => new { Row = n, Count = db.NegotiationItems.Count(i => i.NegotiationId == n.Id) }).ToListAsync(ct);
        var items = rows.Select(r => NegotiationEntityMapper.ToSummary(r.Row, r.Count, offset)).ToList();
        return new PageView<NegotiationSummary>(items, page, pageSize, totalItems, (totalItems + pageSize - 1) / pageSize);
    }

    // ---------------------------------------------------------------- utilidades

    private async Task<NegotiationView> ReadViewAsync(string id, CancellationToken ct)
    {
        var n = await db.Negotiations.AsNoTracking().SingleAsync(x => x.Id == id, ct);
        var items = await db.NegotiationItems.AsNoTracking().Where(i => i.NegotiationId == id).ToListAsync(ct);
        return NegotiationEntityMapper.ToView(n, items, clock.Now.Offset);
    }

    private Task<bool> SupplierHasLimitAsync(string supplierId, CancellationToken ct) =>
        db.Suppliers.AsNoTracking().AnyAsync(s => s.Id == supplierId && s.LimitCents != null, ct);

    private void AddAudit(
        string negotiationId, string supplierId, string kind, string? from, string? to, string actor, long occurredMs,
        string? scope, string? movement, decimal? amount, string note, string correlationId, string? outcome = null) =>
        db.AuditLog.Add(new AuditLogEntity
        {
            NegotiationId = negotiationId, SupplierId = supplierId, Kind = kind, FromStatus = from, ToStatus = to, Actor = actor,
            OccurredAt = occurredMs, CreditScope = scope, CreditMovement = movement, Amount = amount, Outcome = outcome,
            Note = note, CorrelationId = correlationId,
        });

    private async Task SaveAsync(CancellationToken ct)
    {
        await db.SaveChangesAsync(ct);
        db.ChangeTracker.Clear();
    }
}
