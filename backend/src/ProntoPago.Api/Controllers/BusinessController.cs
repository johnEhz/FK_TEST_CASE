using System.ComponentModel.DataAnnotations;
using System.Globalization;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using System.Text.Json;
using System.Text.Json.Serialization;
using ProntoPago.Api.Http;
using ProntoPago.Application.Credit;
using ProntoPago.Application.Invoices;
using ProntoPago.Application.Negotiations;
using ProntoPago.Application.Ports;
using ProntoPago.Domain;
using ProntoPago.Domain.Errors;

namespace ProntoPago.Api.Controllers;

/// <summary>Formato del contrato: montos con 2 decimales y tasas con 4, como texto (ADR-003).</summary>
public static class Fmt
{
    public static string Money(decimal v) => v.ToString("0.00", CultureInfo.InvariantCulture);
    public static string Rate(decimal v) => v.ToString("0.0000", CultureInfo.InvariantCulture);
    public static string Date(DateOnly v) => v.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
}

public sealed record InvoiceReasonDto(string Code, string Message);

public sealed record InvoiceDto(
    string Id, string Amount, string DueDate, string Status, int TermDays, bool Eligible, IReadOnlyList<InvoiceReasonDto> IneligibleReasons);

public sealed record InvoiceListDto(string ValueDate, IReadOnlyList<InvoiceDto> Items);

public sealed record SimulateRequest([Required] List<string?>? InvoiceIds);

public sealed record NegotiationItemDto(
    string InvoiceId, string Amount, int TermDays, string AnnualRate, string Discount, string Commission, string Net);

public sealed record TotalsDto(string Amount, string Discount, string Commission, string Net);

public sealed record NegotiationDto(
    string Id, string Status, string SupplierId, string ValueDate, DateTimeOffset CreatedAt, DateTimeOffset ExpiresAt,
    DateTimeOffset? ConfirmedAt, IReadOnlyList<NegotiationItemDto> Items, TotalsDto Totals, string? PaymentReference,
    int DisbursementCycle, bool PaymentUnconfirmed);

public sealed record PayerCreditDto(string? Id, string? Name, string Limit, string Reserved, string Used, string Available);

public sealed record SupplierCreditDto(string SupplierId, string Name, string? Limit, string Reserved, string Used, string? Available);

/// <summary>SupplierCreditView u OperatorCreditView del contrato: los campos del otro rol se omiten, no van en null.</summary>
public sealed record CreditDto(
    string View,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? PayerLimit,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? PayerAvailable,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] SupplierCreditDto? Supplier,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] PayerCreditDto? Payer,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] IReadOnlyList<SupplierCreditDto>? Suppliers);

[ApiController]
[Route("api/v1")]
public sealed class BusinessController(
    InvoiceQueryService invoices, SimulateService simulate, CreditService credit,
    IOptions<Microsoft.AspNetCore.Mvc.JsonOptions> json) : ControllerBase
{
    private string SupplierId => User.FindFirst("supplier_id")?.Value
        ?? throw new ProntoPagoException(ErrorCode.Forbidden, "No tiene permiso para esta operación.");

    /// <summary>RF-01.</summary>
    [HttpGet("invoices")]
    [Authorize(Roles = Roles.Supplier)]
    public async Task<InvoiceListDto> ListInvoices(CancellationToken ct)
    {
        var r = await invoices.ListAsync(SupplierId, ct);
        return new InvoiceListDto(Fmt.Date(r.ValueDate), r.Items.Select(i => new InvoiceDto(
            i.Id, Fmt.Money(i.Amount), Fmt.Date(i.DueDate), i.Status, i.TermDays, i.Eligible,
            i.Reasons.Select(x => new InvoiceReasonDto(x.Code, x.Message)).ToList())).ToList());
    }

    /// <summary>RF-02. Crea la cotización en QUOTED. No reserva cupo ni facturas.</summary>
    [HttpPost("negotiations/simulate")]
    [Authorize(Roles = Roles.Supplier)]
    [ProducesResponseType(typeof(NegotiationDto), StatusCodes.Status201Created)]
    public async Task<IActionResult> Simulate(SimulateRequest request, CancellationToken ct)
    {
        // El mismo texto JSON se guarda con la clave de idempotencia y se devuelve al cliente.
        string? body = null;
        await simulate.SimulateAsync(SupplierId, request.InvoiceIds!, ErrorWriter.CorrelationOf(HttpContext), quote =>
        {
            body = JsonSerializer.Serialize(ToDto(quote), json.Value.JsonSerializerOptions);
            return new StoredResponse(StatusCodes.Status201Created, body);
        }, ct);
        return new ContentResult { Content = body, ContentType = "application/json; charset=utf-8", StatusCode = StatusCodes.Status201Created };
    }

    /// <summary>RF-07. La forma depende del rol (SUP-10).</summary>
    [HttpGet("credit")]
    [Authorize(Roles = $"{Roles.Supplier},{Roles.Operator}")]
    public async Task<CreditDto> GetCredit(CancellationToken ct)
    {
        var role = User.FindFirst("role")!.Value;
        var v = await credit.GetAsync(role, User.FindFirst("supplier_id")?.Value, ct);
        return new CreditDto(v.View, Opt(v.PayerLimit), Opt(v.PayerAvailable), v.Supplier is null ? null : Map(v.Supplier),
            v.Payer is null ? null : new PayerCreditDto(v.Payer.Id, v.Payer.Name, Fmt.Money(v.Payer.Limit),
                Fmt.Money(v.Payer.Reserved), Fmt.Money(v.Payer.Used), Fmt.Money(v.Payer.Available)),
            v.Suppliers?.Select(Map).ToList());
    }

    private static string? Opt(decimal? v) => v is null ? null : Fmt.Money(v.Value);

    private static SupplierCreditDto Map(SupplierCreditView s) =>
        new(s.SupplierId, s.Name, Opt(s.Limit), Fmt.Money(s.Reserved), Fmt.Money(s.Used), Opt(s.Available));

    private static NegotiationDto ToDto(Quote q) => new(
        q.Id.ToString("D"), "QUOTED", q.SupplierId, Fmt.Date(q.ValueDate), q.CreatedAt, q.ExpiresAt, null,
        q.Items.Select(i => new NegotiationItemDto(i.InvoiceId, Fmt.Money(i.Amount), i.TermDays, Fmt.Rate(i.AnnualRate),
            Fmt.Money(i.Discount), Fmt.Money(i.Commission), Fmt.Money(i.Net))).ToList(),
        new TotalsDto(Fmt.Money(q.Totals.Amount), Fmt.Money(q.Totals.Discount), Fmt.Money(q.Totals.Commission), Fmt.Money(q.Totals.Net)),
        null, 0, false);
}


