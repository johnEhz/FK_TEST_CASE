using System.ComponentModel.DataAnnotations;

namespace ProntoPago.Api.Contracts;

/// <summary>ADR-028: cuerpo de POST /invoices/selection-summary. Solo ids; nada mas se acepta.</summary>
public sealed record InvoiceSelectionRequest([Required] List<string?>? InvoiceIds);