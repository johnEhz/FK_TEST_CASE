using System.Globalization;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using ProntoPago.Application.Ports;
using ProntoPago.Domain.Calendar;
using ProntoPago.Domain.Errors;
using ProntoPago.Domain.Invoices;
using ProntoPago.Domain.Negotiations;
using ProntoPago.Infrastructure.Persistence.Entities;

namespace ProntoPago.Infrastructure.Persistence;

/// <summary>
/// Escrituras de negociaciones (ADR-005, ADR-008, ADR-011). Cada operación es una transacción que empieza con una
/// escritura condicional (nunca leer, comparar y escribir) y comprueba las filas afectadas de cada UPDATE.
/// </summary>
public sealed class EfNegotiationOperations(AppDbContext db, IClock clock, ITreasuryGateway treasury) : INegotiationOperations
{
    private const int MaxAttempts = 3;
    private const string Payer = "PAYER";
    private const string SupplierScope = "SUPPLIER";

    private static long Cents(decimal v) => decimal.ToInt64(v * 100m);

    private static string Iso(DateOnly d) => d.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    // ADR-001 regla 1: SQLITE_BUSY (5) o SQLITE_LOCKED (6) se reintenta como máximo 3 veces.
    private static async Task<T> Retry<T>(Func<Task<T>> operation, CancellationToken ct)
    {
        for (var attempt = 1; ; attempt++)
        {
            try
            {
                return await operation();
            }
            catch (SqliteException ex) when (ex.SqliteErrorCode is 5 or 6 && attempt < MaxAttempts)
            {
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
        var valueDate = Iso(c.ValueDate);
        var actor = $"SUPPLIER:{c.SupplierId}";

        await using var tx = await db.Database.BeginTransactionAsync(ct);

        // 1. Primera escritura: transición condicional sobre el estado, la vigencia y la fecha valor de la cotización.
        var changed = await db.Database.ExecuteSqlInterpolatedAsync($"""
            UPDATE negotiations
            SET status = {t.To}, version = version + 1, confirmed_at = {nowMs},
                payment_reference = {c.PaymentReference}, disbursement_cycle = 1
            WHERE id = {id} AND supplier_id = {c.SupplierId} AND status = {t.From}
              AND expires_at > {nowMs} AND value_date = {valueDate}
            """, ct);
        if (changed == 0)
        {
            await tx.RollbackAsync(ct);
            throw await DiagnoseConfirmAsync(c, ct);
        }

        var items = await db.NegotiationItems.AsNoTracking().Where(i => i.NegotiationId == id).OrderBy(i => i.InvoiceId).ToListAsync(ct);
        var total = Cents(items.Sum(i => i.Amount)); // RN-12: suma del valor de las facturas, no del neto

        // 2. Facturas: reserva condicional con el valor cotizado (RN-08). Todo o nada (RN-09).
        var failed = new List<string>();
        foreach (var item in items)
        {
            var amountCents = Cents(item.Amount);
            var reserved = await db.Database.ExecuteSqlInterpolatedAsync($"""
                UPDATE invoices SET status = {InvoiceStatuses.Reserved}, negotiation_id = {id}
                WHERE id = {item.InvoiceId} AND supplier_id = {c.SupplierId}
                  AND status = {InvoiceStatuses.Available} AND amount_cents = {amountCents}
                """, ct);
            if (reserved != 1)
            {
                failed.Add(item.InvoiceId);
            }
        }

        if (failed.Count > 0)
        {
            throw await NotEligibleAsync(failed, c.SupplierId, c.ValueDate, ct); // la transacción se revierte al salir
        }

        // 3. Cupo del pagador: escritura condicional atómica, sin leer antes.
        var payer = await db.Database.ExecuteSqlInterpolatedAsync($"""
            UPDATE payers SET reserved_cents = reserved_cents + {total}
            WHERE id = (SELECT payer_id FROM suppliers WHERE id = {c.SupplierId})
              AND limit_cents - reserved_cents - used_cents >= {total}
            """, ct);
        if (payer != 1)
        {
            throw NegotiationErrors.InsufficientCredit(Payer);
        }

        // 4. Límite propio del proveedor (SUP-21), opcional.
        var supplier = await db.Database.ExecuteSqlInterpolatedAsync($"""
            UPDATE suppliers SET reserved_cents = reserved_cents + {total}
            WHERE id = {c.SupplierId} AND (limit_cents IS NULL OR limit_cents - reserved_cents - used_cents >= {total})
            """, ct);
        if (supplier != 1)
        {
            throw NegotiationErrors.InsufficientCredit(SupplierScope);
        }

        // 5. Ítems activos: el índice único parcial es la segunda barrera de RN-08.
        try
        {
            var active = await db.Database.ExecuteSqlInterpolatedAsync(
                $"UPDATE negotiation_items SET is_active = 1 WHERE negotiation_id = {id}", ct);
            if (active != items.Count)
            {
                throw new InvalidOperationException($"Se esperaban {items.Count} ítems activos y fueron {active}.");
            }
        }
        catch (SqliteException ex) when (ex.SqliteErrorCode == 19)
        {
            throw new ProntoPagoException(ErrorCode.InvoicesNotEligible,
                "Una o más facturas no son elegibles. No se creó ninguna negociación.",
                invoices: items.Select(i => new InvoiceError(i.InvoiceId, InvoiceReasons.InActiveNegotiation,
                    "La factura está en una negociación activa.")).ToList());
        }

        // 6. Auditoría (RN-20) y mensaje de desembolso (ADR-007), en la misma transacción.
        await AuditAsync(id, c.SupplierId, "STATE_CHANGE", t.From, t.To, actor, nowMs, null, null, null, "Confirmada", c.CorrelationId, ct);
        await AuditAsync(id, c.SupplierId, "CREDIT_MOVEMENT", null, null, actor, nowMs, Payer, "RESERVE", total, "Cupo del pagador reservado", c.CorrelationId, ct);
        await AuditAsync(id, c.SupplierId, "CREDIT_MOVEMENT", null, null, actor, nowMs, SupplierScope, "RESERVE", total, "Cupo del proveedor reservado", c.CorrelationId, ct);
        var sysMs = c.SystemNow.ToUnixTimeMilliseconds();
        var messageId = Guid.NewGuid().ToString("N");
        var outbox = await db.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO outbox (message_id, type, negotiation_id, cycle, attempt, status, available_at, correlation_id, created_at)
            VALUES ({messageId}, 'DISBURSE', {id}, 1, 0, 'PENDING', {sysMs}, {c.CorrelationId}, {sysMs})
            """, ct);
        if (outbox != 1)
        {
            throw new InvalidOperationException("No se pudo escribir el mensaje de desembolso.");
        }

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
                await ExpireAsync([(id, c.SupplierId)], nowMs, force: true, c.CorrelationId, ct);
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

        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var changed = await db.Database.ExecuteSqlInterpolatedAsync($"""
            UPDATE negotiations SET status = {t.To}, version = version + 1
            WHERE id = {id} AND supplier_id = {c.SupplierId} AND status = {t.From}
            """, ct);
        if (changed == 0)
        {
            await tx.RollbackAsync(ct);
            var row = await db.Negotiations.AsNoTracking().FirstOrDefaultAsync(n => n.Id == id && n.SupplierId == c.SupplierId, ct);
            throw row is null ? NegotiationErrors.NotFound() : NegotiationErrors.TransitionNotAllowed(NegotiationActions.Cancel, row.Status);
        }

        var items = await db.NegotiationItems.AsNoTracking().Where(i => i.NegotiationId == id).ToListAsync(ct);
        var total = Cents(items.Sum(i => i.Amount));
        await ReleaseReservationAsync(id, c.SupplierId, items.Count, total, ct);
        await db.Database.ExecuteSqlInterpolatedAsync(
            $"UPDATE outbox SET status = 'DONE' WHERE negotiation_id = {id} AND status = 'PENDING'", ct);

        await AuditAsync(id, c.SupplierId, "STATE_CHANGE", t.From, t.To, actor, nowMs, null, null, null, "Cancelada por el proveedor", c.CorrelationId, ct);
        await AuditAsync(id, c.SupplierId, "CREDIT_MOVEMENT", null, null, actor, nowMs, Payer, "RELEASE", total, "Cupo del pagador liberado", c.CorrelationId, ct);
        await AuditAsync(id, c.SupplierId, "CREDIT_MOVEMENT", null, null, actor, nowMs, SupplierScope, "RELEASE", total, "Cupo del proveedor liberado", c.CorrelationId, ct);

        var view = await ReadViewAsync(id, ct);
        await beforeCommit(view, ct);
        await tx.CommitAsync(ct);
        return view;
    }

    /// <summary>
    /// Libera facturas, ítems y cupo (RN-14). Cada UPDATE debe afectar las filas esperadas: un 0 aborta la transacción
    /// (ADR-005, conteo de filas obligatorio).
    /// </summary>
    private async Task ReleaseReservationAsync(string negotiationId, string supplierId, int itemCount, long total, CancellationToken ct)
    {
        var invoices = await db.Database.ExecuteSqlInterpolatedAsync($"""
            UPDATE invoices SET status = {InvoiceStatuses.Available}, negotiation_id = NULL
            WHERE negotiation_id = {negotiationId} AND status = {InvoiceStatuses.Reserved}
            """, ct);
        Expect(invoices, itemCount, "facturas");
        var items = await db.Database.ExecuteSqlInterpolatedAsync(
            $"UPDATE negotiation_items SET is_active = 0 WHERE negotiation_id = {negotiationId}", ct);
        Expect(items, itemCount, "ítems");
        var payer = await db.Database.ExecuteSqlInterpolatedAsync($"""
            UPDATE payers SET reserved_cents = reserved_cents - {total}
            WHERE id = (SELECT payer_id FROM suppliers WHERE id = {supplierId}) AND reserved_cents >= {total}
            """, ct);
        Expect(payer, 1, "cupo del pagador");
        var supplier = await db.Database.ExecuteSqlInterpolatedAsync($"""
            UPDATE suppliers SET reserved_cents = reserved_cents - {total} WHERE id = {supplierId} AND reserved_cents >= {total}
            """, ct);
        Expect(supplier, 1, "cupo del proveedor");
    }

    private static void Expect(int actual, int expected, string what)
    {
        if (actual != expected)
        {
            throw new InvalidOperationException($"Liberación inconsistente ({what}): se esperaban {expected} filas y fueron {actual}.");
        }
    }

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
        var cycle = current.DisbursementCycle;
        var supplierId = current.SupplierId;
        db.Outbox.Add(new OutboxMessageEntity
        {
            MessageId = Guid.NewGuid().ToString("N"), Type = "DISBURSE", NegotiationId = id, Cycle = cycle, Attempt = 0,
            Status = "PENDING", AvailableAt = sysMs, CorrelationId = c.CorrelationId, CreatedAt = sysMs,
        });
        await db.SaveChangesAsync(ct);
        db.ChangeTracker.Clear();
        await AuditAsync(id, supplierId, "STATE_CHANGE", t.From, t.To, $"OPERATOR:{c.OperatorId}", nowMs, null, null, null,
            $"Reintento del operador (ciclo {cycle})", c.CorrelationId, ct);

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

        var row = await db.Negotiations.AsNoTracking().FirstOrDefaultAsync(n => n.Id == id, ct);
        if (row is null)
        {
            throw NegotiationErrors.NotFound();
        }

        if (row.Status != t.From)
        {
            throw NegotiationErrors.TransitionNotAllowed(NegotiationActions.Close, row.Status);
        }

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

        var items = await db.NegotiationItems.AsNoTracking().Where(i => i.NegotiationId == id).ToListAsync(ct);
        var total = Cents(items.Sum(i => i.Amount));
        await ReleaseReservationAsync(id, row.SupplierId, items.Count, total, ct);
        await db.Outbox.Where(o => o.NegotiationId == id && o.Status == "PENDING")
            .ExecuteUpdateAsync(s => s.SetProperty(o => o.Status, "DONE").SetProperty(o => o.LeaseOwner, (string?)null).SetProperty(o => o.LeaseUntil, (long?)null), ct);
        await AuditAsync(id, row.SupplierId, "TREASURY_QUERY", null, null, actor, nowMs, null, null, null, "Tesorería no tiene pago para la referencia", c.CorrelationId, ct, "NOT_FOUND");
        await AuditAsync(id, row.SupplierId, "STATE_CHANGE", t.From, t.To, actor, nowMs, null, null, null, "Cerrada por el operador", c.CorrelationId, ct);
        await AuditAsync(id, row.SupplierId, "CREDIT_MOVEMENT", null, null, actor, nowMs, Payer, "RELEASE", total, "Cupo del pagador liberado", c.CorrelationId, ct);
        await AuditAsync(id, row.SupplierId, "CREDIT_MOVEMENT", null, null, actor, nowMs, SupplierScope, "RELEASE", total, "Cupo del proveedor liberado", c.CorrelationId, ct);

        var view = await ReadViewAsync(id, ct);
        await beforeCommit(view, ct);
        await tx.CommitAsync(ct);
        return view;
    }

    private async Task AuditOnlyAsync(NegotiationEntity row, string actor, long nowMs, string outcome, string note, string correlationId, CancellationToken ct)
    {
        await AuditAsync(row.Id, row.SupplierId, "TREASURY_QUERY", null, null, actor, nowMs, null, null, null, note, correlationId, ct, outcome);
    }

    private async Task<ProntoPagoException> DiagnoseOperatorAsync(string id, string action, CancellationToken ct)
    {
        var status = await db.Negotiations.AsNoTracking().Where(n => n.Id == id).Select(n => n.Status).FirstOrDefaultAsync(ct);
        return status is null ? NegotiationErrors.NotFound() : NegotiationErrors.TransitionNotAllowed(action, status);
    }

    public Task SweepExpiredAsync(DateTimeOffset now, string correlationId, CancellationToken ct) =>
        ExpireDueAsync(now, null, null, correlationId, ct);

    // ---------------------------------------------------------------- vencimiento (ADR-011)

    private Task ExpireAsync(IReadOnlyList<(string Id, string SupplierId)> targets, long nowMs, bool force, string correlationId, CancellationToken ct) =>
        Retry(async () =>
        {
            var t = NegotiationStateMachine.For(NegotiationActions.Expire);
            var forced = force ? 1 : 0;
            await using var tx = await db.Database.BeginTransactionAsync(ct);
            foreach (var (id, supplierId) in targets)
            {
                var n = await db.Database.ExecuteSqlInterpolatedAsync($"""
                    UPDATE negotiations SET status = {t.To}, version = version + 1
                    WHERE id = {id} AND status = {t.From} AND ({forced} = 1 OR expires_at <= {nowMs})
                    """, ct);
                if (n == 1) // con varias instancias, una fila ya cambiada por otra no se audita dos veces
                {
                    await AuditAsync(id, supplierId, "STATE_CHANGE", t.From, t.To, "SYSTEM", nowMs, null, null, null, "Cotización vencida", correlationId, ct);
                }
            }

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
        var timeline = audit.Select((a, i) => new TimelineEvent(
            i + 1, DateTimeOffset.FromUnixTimeMilliseconds(a.OccurredAt).ToOffset(offset), a.Kind, a.FromStatus, a.ToStatus,
            a.Actor, a.CorrelationId, a.Note ?? string.Empty, a.CreditScope, a.CreditMovement, a.Amount, a.Attempt, a.Outcome)).ToList();
        return new NegotiationDetailView(view, timeline);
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
            .Select(n => new
            {
                Row = n,
                Count = db.NegotiationItems.Count(i => i.NegotiationId == n.Id),
            }).ToListAsync(ct);
        var items = rows.Select(r => new NegotiationSummary(
            Guid.Parse(r.Row.Id), r.Row.Status, r.Row.SupplierId, r.Row.ValueDate,
            DateTimeOffset.FromUnixTimeMilliseconds(r.Row.CreatedAt).ToOffset(offset),
            DateTimeOffset.FromUnixTimeMilliseconds(r.Row.ExpiresAt).ToOffset(offset), r.Count,
            new QuoteTotals(r.Row.TotalAmount, r.Row.TotalDiscount, r.Row.TotalCommission, r.Row.TotalNet),
            r.Row.PaymentUnconfirmed)).ToList();
        return new PageView<NegotiationSummary>(items, page, pageSize, totalItems, (int)Math.Ceiling(totalItems / (double)pageSize));
    }

    // ---------------------------------------------------------------- utilidades

    private async Task<NegotiationView> ReadViewAsync(string id, CancellationToken ct)
    {
        var n = await db.Negotiations.AsNoTracking().SingleAsync(x => x.Id == id, ct);
        var items = await db.NegotiationItems.AsNoTracking().Where(i => i.NegotiationId == id).OrderBy(i => i.InvoiceId).ToListAsync(ct);
        var offset = clock.Now.Offset;
        return new NegotiationView(
            Guid.Parse(n.Id), n.Status, n.SupplierId, n.ValueDate,
            DateTimeOffset.FromUnixTimeMilliseconds(n.CreatedAt).ToOffset(offset),
            DateTimeOffset.FromUnixTimeMilliseconds(n.ExpiresAt).ToOffset(offset),
            n.ConfirmedAt is null ? null : DateTimeOffset.FromUnixTimeMilliseconds(n.ConfirmedAt.Value).ToOffset(offset),
            items.Select(i => new QuoteItem(i.InvoiceId, i.Amount, i.TermDays,
                decimal.Parse(i.AnnualRate, CultureInfo.InvariantCulture), i.Discount, i.Commission, i.Net)).ToList(),
            new QuoteTotals(n.TotalAmount, n.TotalDiscount, n.TotalCommission, n.TotalNet),
            n.PaymentReference, n.DisbursementCycle, n.PaymentUnconfirmed);
    }

    private async Task AuditAsync(
        string negotiationId, string supplierId, string kind, string? from, string? to, string actor, long occurredMs,
        string? scope, string? movement, long? amountCents, string note, string correlationId, CancellationToken ct,
        string? outcome = null)
    {
        var rows = await db.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO audit_log (negotiation_id, supplier_id, kind, from_status, to_status, actor, occurred_at,
                                   credit_scope, credit_movement, amount_cents, outcome, note, correlation_id)
            VALUES ({negotiationId}, {supplierId}, {kind}, {from}, {to}, {actor}, {occurredMs},
                    {scope}, {movement}, {amountCents}, {outcome}, {note}, {correlationId})
            """, ct);
        Expect(rows, 1, "auditoría");
    }
}
