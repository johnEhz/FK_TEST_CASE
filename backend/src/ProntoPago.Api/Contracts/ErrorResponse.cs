using System.Text.Json;
using System.Text.Json.Serialization;
using ProntoPago.Domain.Errors;

namespace ProntoPago.Api.Contracts;

public sealed record ErrorResponse(
    string Code,
    string Message,
    string CorrelationId,
    IReadOnlyList<FieldError>? Fields = null,
    IReadOnlyList<InvoiceError>? Invoices = null,
    IReadOnlyDictionary<string, string>? Context = null);
