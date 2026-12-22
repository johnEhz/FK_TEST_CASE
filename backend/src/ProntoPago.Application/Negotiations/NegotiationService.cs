using ProntoPago.Application.Ports;
using ProntoPago.Domain;
using ProntoPago.Domain.Calendar;
using ProntoPago.Domain.Errors;
using ProntoPago.Domain.Negotiations;

namespace ProntoPago.Application.Negotiations;

/// <summary>RF-03 confirmar, RF-06 cancelar, RF-04 consultar, RF-05 y RF-08 listar.</summary>
public sealed class NegotiationService(
    INegotiationOperations negotiations, IIdempotencyScope idempotency, IClock clock, TimeProvider systemClock, BusinessCalendar calendar)
{
    public async Task<NegotiationView> ConfirmAsync(
        string supplierId, string id, string correlationId, Func<NegotiationView, StoredResponse> render, CancellationToken ct)
    {
        var guid = ParseId(id);
        var command = new ConfirmCommand(guid, supplierId, clock.Now, calendar.ValueDate(clock.BusinessDate), systemClock.GetUtcNow(),
            "PAY-" + guid.ToString("N"), correlationId); // referencia determinista (ADR-008)
        return await negotiations.ConfirmAsync(command, (view, token) => SaveResponse(view, render, token), ct);
    }

    public async Task<NegotiationView> CancelAsync(
        string supplierId, string id, string correlationId, Func<NegotiationView, StoredResponse> render, CancellationToken ct)
    {
        var command = new CancelCommand(ParseId(id), supplierId, clock.Now, systemClock.GetUtcNow(), correlationId);
        return await negotiations.CancelAsync(command, (view, token) => SaveResponse(view, render, token), ct);
    }

    public async Task<NegotiationView> RetryAsync(
        string operatorId, string id, string correlationId, Func<NegotiationView, StoredResponse> render, CancellationToken ct) =>
        await negotiations.RetryAsync(Operator(operatorId, id, correlationId), (view, token) => SaveResponse(view, render, token), ct);

    public async Task<NegotiationView> CloseAsync(
        string operatorId, string id, string correlationId, Func<NegotiationView, StoredResponse> render, CancellationToken ct) =>
        await negotiations.CloseAsync(Operator(operatorId, id, correlationId), (view, token) => SaveResponse(view, render, token), ct);

    private OperatorCommand Operator(string operatorId, string id, string correlationId) =>
        new(ParseId(id), operatorId, clock.Now, systemClock.GetUtcNow(), correlationId);

    public async Task<NegotiationDetailView> GetAsync(string role, string? supplierId, string id, string correlationId, CancellationToken ct) =>
        await negotiations.GetAsync(Scope(role, supplierId), ParseId(id), clock.Now, correlationId, ct)
            ?? throw NegotiationErrors.NotFound();

    public async Task<PageView<NegotiationSummary>> ListAsync(
        string role, string? supplierId, string? status, int page, int pageSize, string correlationId, CancellationToken ct)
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

        return await negotiations.ListAsync(Scope(role, supplierId), status, page, pageSize, clock.Now, correlationId, ct);
    }

    // Un id que no es un UUID se trata como inexistente: no revela nada (ES-11).
    private static Guid ParseId(string id) => Guid.TryParse(id, out var g) ? g : throw NegotiationErrors.NotFound();

    private static string? Scope(string role, string? supplierId) =>
        role == Roles.Operator ? null : supplierId ?? throw NegotiationErrors.NotFound();

    private async Task SaveResponse(NegotiationView view, Func<NegotiationView, StoredResponse> render, CancellationToken ct)
    {
        var response = render(view);
        if (idempotency.IsActive)
        {
            await idempotency.CompleteAsync(response.Status, response.Body, ct);
        }
    }
}
