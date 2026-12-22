using System.Text.Json;
using System.Text.Json.Serialization;
using ProntoPago.Domain.Errors;

namespace ProntoPago.Api.Http;

public sealed record ErrorResponse(
    string Code,
    string Message,
    string CorrelationId,
    IReadOnlyList<FieldError>? Fields = null,
    IReadOnlyList<InvoiceError>? Invoices = null,
    IReadOnlyDictionary<string, string>? Context = null);

/// <summary>Formato de error estable de docs/api/errors.md.</summary>
public static class ErrorWriter
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };

    public static int StatusOf(ErrorCode code) => code switch
    {
        ErrorCode.ValidationError or ErrorCode.IdempotencyKeyRequired => StatusCodes.Status400BadRequest,
        ErrorCode.Unauthenticated => StatusCodes.Status401Unauthorized,
        ErrorCode.Forbidden => StatusCodes.Status403Forbidden,
        ErrorCode.NotFound => StatusCodes.Status404NotFound,
        ErrorCode.InvoicesNotEligible or ErrorCode.IdempotencyKeyReused => StatusCodes.Status422UnprocessableEntity,
        ErrorCode.InsufficientCredit or ErrorCode.QuoteExpired or ErrorCode.TransitionNotAllowed
            or ErrorCode.RequestInProgress => StatusCodes.Status409Conflict,
        _ => StatusCodes.Status500InternalServerError,
    };

    /// <summary>ValidationError a VALIDATION_ERROR.</summary>
    public static string Literal(ErrorCode code) =>
        string.Concat(code.ToString().Select((c, i) => i > 0 && char.IsUpper(c) ? "_" + c : c.ToString())).ToUpperInvariant();

    public static string CorrelationOf(HttpContext http) =>
        http.Items.TryGetValue(CorrelationMiddleware.ItemKey, out var v) && v is string s ? s : http.TraceIdentifier;

    public static Task WriteAsync(HttpContext http, ProntoPagoException ex) =>
        WriteAsync(http, ex.Code, ex.Message, ex.Fields, ex.Invoices, ex.Context);

    public static Task WriteAsync(HttpContext http, ErrorCode code, string message,
        IReadOnlyList<FieldError>? fields = null, IReadOnlyList<InvoiceError>? invoices = null,
        IReadOnlyDictionary<string, string>? context = null)
    {
        var response = http.Response;
        response.Clear();
        response.StatusCode = StatusOf(code);
        response.ContentType = "application/json; charset=utf-8";
        if (code == ErrorCode.Unauthenticated)
        {
            response.Headers.WWWAuthenticate = "Bearer"; // sin error_description: no distingue la causa
        }

        if (code == ErrorCode.RequestInProgress)
        {
            response.Headers.RetryAfter = "1";
        }

        var body = new ErrorResponse(Literal(code), message, CorrelationOf(http), fields, invoices, context);
        return response.WriteAsync(JsonSerializer.Serialize(body, Json), http.RequestAborted);
    }
}
