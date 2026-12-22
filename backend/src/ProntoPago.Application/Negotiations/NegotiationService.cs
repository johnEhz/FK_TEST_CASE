using ProntoPago.Application.Ports;
using ProntoPago.Domain;
using ProntoPago.Domain.Calendar;
using ProntoPago.Domain.Errors;
using ProntoPago.Domain.Negotiations;

namespace ProntoPago.Application.Negotiations;

/// <summary>RF-03 confirmar, RF-06 cancelar, RF-04 consultar, RF-05 y RF-08 listar.</summary>
public sealed class NegotiationService(
    INegotiationOperations negotiations, IIdempotencyScope idempotency, IClock clock, TimeProvider systemClock, BusinessCalendar calendar,
    ICorrelationContext correlation, IStoredResponseRenderer renderer, CreditImpactService creditImpact)
{
    public async Task<NegotiationView> ConfirmAsync(
        string supplierId, string id, CancellationToken ct)
    {
        var guid = ParseId(id);
        var command = new ConfirmCommand(guid, supplierId, clock.Now, calendar.ValueDate(clock.BusinessDate), systemClock.GetUtcNow(),
            "PAY-" + guid.ToString("N"), correlation.Id); // referencia determinista (ADR-008)
        return await negotiations.ConfirmAsync(command, (view, token) => SaveResponse(view, token), ct);
    }

    public async Task<NegotiationView> CancelAsync(
        string supplierId, string id, CancellationToken ct)
    {
        var command = new CancelCommand(ParseId(id), supplierId, clock.Now, systemClock.GetUtcNow(), correlation.Id);
        return await negotiations.CancelAsync(command, (view, token) => SaveResponse(view, token), ct);
    }

    public async Task<NegotiationView> RetryAsync(
        string operatorId, string id, CancellationToken ct) =>
        await negotiations.RetryAsync(Operator(operatorId, id), (view, token) => SaveResponse(view, token), ct);

    public async Task<NegotiationView> CloseAsync(
        string operatorId, string id, CancellationToken ct) =>
        await negotiations.CloseAsync(Operator(operatorId, id), (view, token) => SaveResponse(view, token), ct);

    private OperatorCommand Operator(string operatorId, string id) =>
        new(ParseId(id), operatorId, clock.Now, systemClock.GetUtcNow(), correlation.Id);

    public async Task<NegotiationDetailView> GetAsync(string role, string? supplierId, string id, CancellationToken ct)
    {
        var detail = await negotiations.GetAsync(Scope(role, supplierId), ParseId(id), clock.Now, correlation.Id, ct)
            ?? throw NegotiationErrors.NotFound();
        var n = detail.Negotiation;
        if (n.Status != NegotiationStatuses.Quoted)
        {
            return detail;
        }

        // ADR-024: solo en QUOTED, calculado en cada lectura con los saldos de la base.
        var impact = await creditImpact.ForAsync(n.SupplierId, n.Totals.Amount, ct);
        return detail with { Negotiation = n with { CreditImpact = impact } };
    }

    public async Task<PageView<NegotiationSummary>> ListAsync(
        string role, string? supplierId, string? status, int page, int pageSize, CancellationToken ct)
    {
        var fields = new List<FieldError>();
        if (status is not null && !NegotiationStatuses.All.Contains(status))
        {
            fields.Add(new FieldError("status", "INVALID_VALUE", "Estado desconocido."));
        }

        if (page < 1)
        {
            fields.Add(new FieldError("page", "OUT_OF_RANGE", "page debe ser 1 o mayor."));
        }

        if (pageSize is < 1 or > 100)
        {
            fields.Add(new FieldError("pageSize", "OUT_OF_RANGE", "pageSize debe estar entre 1 y 100."));
        }

        if (fields.Count > 0)
        {
            throw new ProntoPagoException(ErrorCode.ValidationError, "La solicitud tiene datos inválidos.", fields);
        }

        return await negotiations.ListAsync(Scope(role, supplierId), status, page, pageSize, clock.Now, correlation.Id, ct);
    }

    // Un id que no es un UUID se trata como inexistente: no revela nada (ES-11).
    private static Guid ParseId(string id) => Guid.TryParse(id, out var g) ? g : throw NegotiationErrors.NotFound();

    private static string? Scope(string role, string? supplierId) =>
        role == Roles.Operator ? null : supplierId ?? throw NegotiationErrors.NotFound();

    private async Task SaveResponse(NegotiationView view, CancellationToken ct)
    {
        var response = renderer.Render(view);
        if (idempotency.IsActive)
        {
            await idempotency.CompleteAsync(response.Status, response.Body, ct);
        }
    }
}
