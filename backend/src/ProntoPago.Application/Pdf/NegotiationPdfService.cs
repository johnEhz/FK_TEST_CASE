using System.Globalization;
using Microsoft.Extensions.Logging;
using ProntoPago.Application.Ports;
using ProntoPago.Domain;
using ProntoPago.Domain.Errors;
using ProntoPago.Domain.Negotiations;

namespace ProntoPago.Application.Pdf;

/// <summary>
/// Autoriza por proveedor, lee con las mismas consultas de <c>GET /negotiations</c> y <c>GET /negotiations/{id}</c>,
/// aplica el tope y entrega el modelo al generador. No guarda nada (ADR-025).
/// </summary>
public sealed class NegotiationPdfService(
    INegotiationOperations negotiations, ICreditStore credit, INegotiationPdfRenderer renderer, IClock clock,
    ICorrelationContext correlation, PdfExportSettings settings, ILogger<NegotiationPdfService> logger) : INegotiationPdfService
{
    public async Task<PdfDocumentResult> ExportOneAsync(string role, string? supplierId, string id, CancellationToken ct)
    {
        if (!Guid.TryParse(id, out var guid))
        {
            throw NegotiationErrors.NotFound(); // un id que no es UUID se trata como inexistente (ES-11)
        }

        var scope = Scope(role, supplierId);
        var detail = await negotiations.GetAsync(scope, guid, clock.Now, correlation.Id, ct) ?? throw NegotiationErrors.NotFound();
        var result = await BuildAsync(isGlobal: false, "todas", scope, [detail], $"negociacion-{detail.Negotiation.Id:D}.pdf", role, ct);
        return result;
    }

    public async Task<PdfDocumentResult> ExportAllAsync(
        string role, string? supplierId, string? status, IReadOnlyCollection<string> unsupportedParameters, CancellationToken ct)
    {
        var fields = unsupportedParameters
            .Select(p => new FieldError(p, "NOT_SUPPORTED", "El PDF no se pagina: este parámetro no se acepta."))
            .ToList();
        if (status is not null && !NegotiationStatuses.All.Contains(status))
        {
            fields.Add(new FieldError("status", "INVALID_VALUE", "Estado desconocido."));
        }

        if (fields.Count > 0)
        {
            throw new ProntoPagoException(ErrorCode.ValidationError, "La solicitud tiene datos inválidos.", fields);
        }

        var scope = Scope(role, supplierId);
        var limit = settings.MaxNegotiations;
        // Misma consulta y mismo orden que el listado (SUP-06). TotalItems cuenta con el mismo predicado.
        var page = await negotiations.ListAsync(scope, status, 1, limit, clock.Now, correlation.Id, ct);
        if (page.TotalItems > limit)
        {
            throw NegotiationErrors.ExportTooLarge(limit, page.TotalItems);
        }

        var details = new List<NegotiationDetailView>(page.Items.Count);
        foreach (var summary in page.Items)
        {
            var detail = await negotiations.GetAsync(scope, summary.Id, clock.Now, correlation.Id, ct);
            if (detail is not null)
            {
                details.Add(detail);
            }
        }

        var filter = status?.ToLowerInvariant() ?? "todas";
        var fileName = $"negociaciones-{filter}-{clock.BusinessDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)}.pdf";
        return await BuildAsync(isGlobal: true, filter, scope, details, fileName, role, ct);
    }

    private async Task<PdfDocumentResult> BuildAsync(
        bool isGlobal, string filter, string? scope, IReadOnlyList<NegotiationDetailView> details, string fileName, string role,
        CancellationToken ct)
    {
        var payer = await credit.GetPayerAsync(ct);
        // RN-01: la suma de valores ya redondeados por negociación.
        var grand = new QuoteTotals(
            details.Sum(d => d.Negotiation.Totals.Amount), details.Sum(d => d.Negotiation.Totals.Discount),
            details.Sum(d => d.Negotiation.Totals.Commission), details.Sum(d => d.Negotiation.Totals.Net));
        var model = new NegotiationPdfModel(isGlobal, filter, scope, clock.Now, correlation.Id, payer.Id, payer.Name, details, grand);
        var content = renderer.Render(model);
        logger.LogInformation(
            "PDF generado. correlationId={CorrelationId} role={Role} supplier={Supplier} negotiations={Count} bytes={Bytes}",
            correlation.Id, role, scope ?? "ALL", details.Count, content.Length);
        return new PdfDocumentResult(fileName, content);
    }

    private static string? Scope(string role, string? supplierId) =>
        role == Roles.Operator ? null : supplierId ?? throw NegotiationErrors.NotFound();
}