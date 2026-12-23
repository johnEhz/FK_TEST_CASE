using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ProntoPago.Api.Contracts;
using ProntoPago.Application.Negotiations;
using ProntoPago.Application.Pdf;
using ProntoPago.Domain;

namespace ProntoPago.Api.Controllers;

[ApiController]
[Route("api/v1/negotiations")]
public sealed class NegotiationsController(
    NegotiationService negotiations, SimulateService simulate, INegotiationPdfService pdf) : ControllerBase
{
    /// <summary>RF-02. Crea la cotización en QUOTED. No reserva cupo ni facturas.</summary>
    [HttpPost("simulate")]
    [Authorize(Roles = Roles.Supplier)]
    [ProducesResponseType<ApiResponse<NegotiationDto>>(StatusCodes.Status201Created)]
    public async Task<IActionResult> Simulate(SimulateRequest request, CancellationToken ct) =>
        ApiResult.Created(NegotiationDtoMapper.ToDto(await simulate.SimulateAsync(User.RequiredSupplierId(), request.InvoiceIds!, ct)));

    /// <summary>RF-03. Responde sin esperar el desembolso.</summary>
    [HttpPost("{negotiationId}/confirm")]
    [Authorize(Roles = Roles.Supplier)]
    [ProducesResponseType<ApiResponse<NegotiationDto>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Confirm(string negotiationId, CancellationToken ct) =>
        ApiResult.Ok(NegotiationDtoMapper.ToDto(await negotiations.ConfirmAsync(User.RequiredSupplierId(), negotiationId, ct)));

    /// <summary>RF-06.</summary>
    [HttpPost("{negotiationId}/cancel")]
    [Authorize(Roles = Roles.Supplier)]
    [ProducesResponseType<ApiResponse<NegotiationDto>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Cancel(string negotiationId, CancellationToken ct) =>
        ApiResult.Ok(NegotiationDtoMapper.ToDto(await negotiations.CancelAsync(User.RequiredSupplierId(), negotiationId, ct)));

    /// <summary>RF-09. Un SUPPLIER recibe FORBIDDEN sin importar el id.</summary>
    [HttpPost("{negotiationId}/retry")]
    [Authorize(Roles = Roles.Operator)]
    [ProducesResponseType<ApiResponse<NegotiationDto>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Retry(string negotiationId, CancellationToken ct) =>
        ApiResult.Ok(NegotiationDtoMapper.ToDto(await negotiations.RetryAsync(User.UserId(), negotiationId, ct)));

    /// <summary>RF-09. Consulta la referencia antes de cerrar (SUP-13).</summary>
    [HttpPost("{negotiationId}/close")]
    [Authorize(Roles = Roles.Operator)]
    [ProducesResponseType<ApiResponse<NegotiationDto>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Close(string negotiationId, CancellationToken ct) =>
        ApiResult.Ok(NegotiationDtoMapper.ToDto(await negotiations.CloseAsync(User.UserId(), negotiationId, ct)));
    /// <summary>RF-04. Ajena o inexistente: NOT_FOUND idéntico (ES-11).</summary>
    [HttpGet("{negotiationId}")]
    [Authorize(Roles = $"{Roles.Supplier},{Roles.Operator}")]
    [ProducesResponseType<ApiResponse<NegotiationDetailDto>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Get(string negotiationId, CancellationToken ct) =>
        ApiResult.Ok(NegotiationDtoMapper.ToDetail(await negotiations.GetAsync(User.Role(), User.SupplierId(), negotiationId, ct)));

    /// <summary>RF-05 y RF-08: el alcance lo fija el rol.</summary>
    [HttpGet]
    [Authorize(Roles = $"{Roles.Supplier},{Roles.Operator}")]
    [ProducesResponseType<PagedResponse<NegotiationSummaryDto>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> List(
        [FromQuery] string? status, [FromQuery] PaginationQuery paging, CancellationToken ct) =>
        ApiResult.Page(NegotiationDtoMapper.ToPage(
            await negotiations.ListAsync(User.Role(), User.SupplierId(), status, paging.Page, paging.PageSize, ct)));

    /// <summary>ADR-025. Listado global en PDF, con el mismo filtro y orden que el listado. Sin Idempotency-Key.</summary>
    [HttpGet("pdf")]
    [Authorize(Roles = $"{Roles.Supplier},{Roles.Operator}")]
    [Produces("application/pdf")]
    [ProducesResponseType(typeof(FileContentResult), StatusCodes.Status200OK)]
    public async Task<IActionResult> DownloadAllPdf([FromQuery] NegotiationsPdfQuery query, CancellationToken ct) =>
        Download(await pdf.ExportAllAsync(User.Role(), User.SupplierId(), query.Status, query.UnsupportedParameters(), ct));

    /// <summary>ADR-025. Detalle de una negociación en PDF. Ajena o inexistente: NOT_FOUND idéntico (ES-11).</summary>
    [HttpGet("{negotiationId}/pdf")]
    [Authorize(Roles = $"{Roles.Supplier},{Roles.Operator}")]
    [Produces("application/pdf")]
    [ProducesResponseType(typeof(FileContentResult), StatusCodes.Status200OK)]
    public async Task<IActionResult> DownloadPdf(string negotiationId, CancellationToken ct) =>
        Download(await pdf.ExportOneAsync(User.Role(), User.SupplierId(), negotiationId, ct));

    private FileContentResult Download(PdfDocumentResult result)
    {
        Response.Headers.ContentDisposition = $"attachment; filename=\"{result.FileName}\"";
        Response.Headers.CacheControl = "no-store";
        Response.Headers.XContentTypeOptions = "nosniff";
        return File(result.Content, "application/pdf");
    }}
