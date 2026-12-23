using System.Text.Json;
using ProntoPago.Domain.Errors;

namespace ProntoPago.Api.Http;

/// <summary>Formato de error estable de docs/api/errors.md.</summary>
public static class ErrorWriter
{
    public static int StatusOf(ErrorCode code) => code switch
    {
        ErrorCode.ValidationError or ErrorCode.IdempotencyKeyRequired => StatusCodes.Status400BadRequest,
        ErrorCode.Unauthenticated => StatusCodes.Status401Unauthorized,
        ErrorCode.Forbidden or ErrorCode.RoleNotAssigned => StatusCodes.Status403Forbidden,
        ErrorCode.NotFound => StatusCodes.Status404NotFound,
        ErrorCode.TooManyAttempts => StatusCodes.Status429TooManyRequests,
        ErrorCode.InvoicesNotEligible or ErrorCode.IdempotencyKeyReused or ErrorCode.ExportTooLarge => StatusCodes.Status422UnprocessableEntity,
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
        WriteAsync(http, ex.Code, ex.Message, ex.Fields, ex.Invoices, ex.Context, retryAfterSeconds: ex.RetryAfterSeconds);

    public static Task WriteAsync(HttpContext http, ErrorCode code, string message,
        IReadOnlyList<FieldError>? fields = null, IReadOnlyList<InvoiceError>? invoices = null,
        IReadOnlyDictionary<string, string>? context = null, int? status = null, int? retryAfterSeconds = null)
    {
        var response = http.Response;
        response.Clear();
        response.StatusCode = status ?? StatusOf(code);
        response.ContentType = "application/json; charset=utf-8";
        if (http.Request.Path.Value?.EndsWith("/pdf", StringComparison.OrdinalIgnoreCase) == true)
        {
            response.Headers.CacheControl = "no-store"; // B-02: también los errores de las rutas PDF
        }
        if (code == ErrorCode.Unauthenticated)
        {
            response.Headers.WWWAuthenticate = "Bearer"; // sin error_description: no distingue la causa
        }

        if (code == ErrorCode.TooManyAttempts)
        {
            response.Headers.RetryAfter = Math.Max(1, retryAfterSeconds ?? 1).ToString(System.Globalization.CultureInfo.InvariantCulture);
        }

        if (code == ErrorCode.RequestInProgress)
        {
            response.Headers.RetryAfter = "1";
        }

        var body = new ErrorResponse(Literal(code), message, CorrelationOf(http), fields, invoices, context);
        return response.WriteAsync(JsonSerializer.Serialize(body, ApiJson.ErrorOptions), http.RequestAborted);
    }
}
