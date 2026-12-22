using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using ProntoPago.Api.Http;
using ProntoPago.Application.Negotiations;
using ProntoPago.Application.Ports;
using ProntoPago.Domain;

namespace ProntoPago.Api.Controllers;

public sealed record TimelineEventDto(
    int Sequence, DateTimeOffset OccurredAt, string Type, string? FromStatus, string? ToStatus, string Actor, string CorrelationId,
    string Note, string? CreditScope, string? CreditMovement, string? Amount, int? Attempt, string? Outcome);

public sealed record NegotiationDetailDto(
    string Id, string Status, string SupplierId, string ValueDate, DateTimeOffset CreatedAt, DateTimeOffset ExpiresAt,
    DateTimeOffset? ConfirmedAt, IReadOnlyList<NegotiationItemDto> Items, TotalsDto Totals, string? PaymentReference,
    int DisbursementCycle, bool PaymentUnconfirmed, IReadOnlyList<TimelineEventDto> Timeline);

public sealed record NegotiationSummaryDto(
    string Id, string Status, string SupplierId, string ValueDate, DateTimeOffset CreatedAt, DateTimeOffset ExpiresAt,
    int InvoiceCount, TotalsDto Totals, bool PaymentUnconfirmed);

public sealed record NegotiationPageDto(IReadOnlyList<NegotiationSummaryDto> Items, int Page, int PageSize, int TotalItems, int TotalPages);

[ApiController]
[Route("api/v1/negotiations")]
public sealed class NegotiationsController(NegotiationService negotiations, IOptions<Microsoft.AspNetCore.Mvc.JsonOptions> json) : ControllerBase
{
    private string SupplierId => User.FindFirst("supplier_id")?.Value ?? string.Empty;

    private string OperatorId => User.FindFirst("sub")?.Value ?? string.Empty;

    private string Role => User.FindFirst("role")!.Value;

    private string Correlation => ErrorWriter.CorrelationOf(HttpContext);

    /// <summary>RF-03. Responde sin esperar el desembolso.</summary>
    [HttpPost("{negotiationId}/confirm")]
    [Authorize(Roles = Roles.Supplier)]
    public async Task<IActionResult> Confirm(string negotiationId, CancellationToken ct)
    {
        string? body = null;
        await negotiations.ConfirmAsync(SupplierId, negotiationId, Correlation, view => Render(view, out body), ct);
        return Json(StatusCodes.Status200OK, body!);
    }

    /// <summary>RF-09. Un SUPPLIER recibe FORBIDDEN sin importar el id.</summary>
    [HttpPost("{negotiationId}/retry")]
    [Authorize(Roles = Roles.Operator)]
    public async Task<IActionResult> Retry(string negotiationId, CancellationToken ct)
    {
        string? body = null;
        await negotiations.RetryAsync(OperatorId, negotiationId, Correlation, view => Render(view, out body), ct);
        return Json(StatusCodes.Status200OK, body!);
    }

    /// <summary>RF-09. Consulta la referencia antes de cerrar (SUP-13).</summary>
    [HttpPost("{negotiationId}/close")]
    [Authorize(Roles = Roles.Operator)]
    public async Task<IActionResult> Close(string negotiationId, CancellationToken ct)
    {
        string? body = null;
        await negotiations.CloseAsync(OperatorId, negotiationId, Correlation, view => Render(view, out body), ct);
        return Json(StatusCodes.Status200OK, body!);
    }

    /// <summary>RF-06.</summary>
    [HttpPost("{negotiationId}/cancel")]
    [Authorize(Roles = Roles.Supplier)]
    public async Task<IActionResult> Cancel(string negotiationId, CancellationToken ct)
    {
        string? body = null;
        await negotiations.CancelAsync(SupplierId, negotiationId, Correlation, view => Render(view, out body), ct);
        return Json(StatusCodes.Status200OK, body!);
    }

    /// <summary>RF-04. Ajena o inexistente: NOT_FOUND idéntico (ES-11).</summary>
    [HttpGet("{negotiationId}")]
    [Authorize(Roles = $"{Roles.Supplier},{Roles.Operator}")]
    public async Task<NegotiationDetailDto> Get(string negotiationId, CancellationToken ct)
    {
        var d = await negotiations.GetAsync(Role, SupplierId, negotiationId, Correlation, ct);
        var n = d.Negotiation;
        return new NegotiationDetailDto(n.Id.ToString("D"), n.Status, n.SupplierId, Fmt.Date(n.ValueDate), n.CreatedAt, n.ExpiresAt,
            n.ConfirmedAt, Items(n), Totals(n.Totals), n.PaymentReference, n.DisbursementCycle, n.PaymentUnconfirmed,
            d.Timeline.Select(e => new TimelineEventDto(e.Sequence, e.OccurredAt, e.Type, e.FromStatus, e.ToStatus, e.Actor,
                e.CorrelationId, e.Note, e.CreditScope, e.CreditMovement, e.Amount is null ? null : Fmt.Money(e.Amount.Value),
                e.Attempt, e.Outcome)).ToList());
    }

    /// <summary>RF-05 y RF-08: el alcance lo fija el rol.</summary>
    [HttpGet]
    [Authorize(Roles = $"{Roles.Supplier},{Roles.Operator}")]
    public async Task<NegotiationPageDto> List([FromQuery] string? status, [FromQuery] int page = 1, [FromQuery] int pageSize = 20, CancellationToken ct = default)
    {
        var p = await negotiations.ListAsync(Role, SupplierId, status, page, pageSize, Correlation, ct);
        return new NegotiationPageDto(
            p.Items.Select(n => new NegotiationSummaryDto(n.Id.ToString("D"), n.Status, n.SupplierId, Fmt.Date(n.ValueDate),
                n.CreatedAt, n.ExpiresAt, n.InvoiceCount, Totals(n.Totals), n.PaymentUnconfirmed)).ToList(),
            p.Page, p.PageSize, p.TotalItems, p.TotalPages);
    }

    // El mismo texto JSON se guarda con la clave de idempotencia y se devuelve al cliente.
    private StoredResponse Render(NegotiationView n, out string body)
    {
        var dto = new NegotiationDto(n.Id.ToString("D"), n.Status, n.SupplierId, Fmt.Date(n.ValueDate), n.CreatedAt, n.ExpiresAt,
            n.ConfirmedAt, Items(n), Totals(n.Totals), n.PaymentReference, n.DisbursementCycle, n.PaymentUnconfirmed);
        body = JsonSerializer.Serialize(dto, json.Value.JsonSerializerOptions);
        return new StoredResponse(StatusCodes.Status200OK, body);
    }

    private static ContentResult Json(int status, string body) =>
        new() { Content = body, ContentType = "application/json; charset=utf-8", StatusCode = status };

    private static List<NegotiationItemDto> Items(NegotiationView n) =>
        n.Items.Select(i => new NegotiationItemDto(i.InvoiceId, Fmt.Money(i.Amount), i.TermDays, Fmt.Rate(i.AnnualRate),
            Fmt.Money(i.Discount), Fmt.Money(i.Commission), Fmt.Money(i.Net))).ToList();

    private static TotalsDto Totals(QuoteTotals t) =>
        new(Fmt.Money(t.Amount), Fmt.Money(t.Discount), Fmt.Money(t.Commission), Fmt.Money(t.Net));
}
