namespace ProntoPago.Domain.Errors;

/// <summary>Error de negocio o de entrada que el manejador global traduce al formato estable.</summary>
public sealed class ProntoPagoException : Exception
{
    public ProntoPagoException(
        ErrorCode code,
        string message,
        IReadOnlyList<FieldError>? fields = null,
        IReadOnlyList<InvoiceError>? invoices = null,
        IReadOnlyDictionary<string, string>? context = null,
        int? retryAfterSeconds = null)
        : base(message)
    {
        Code = code;
        Fields = fields;
        Invoices = invoices;
        Context = context;
        RetryAfterSeconds = retryAfterSeconds;
    }

    public ErrorCode Code { get; }
    public IReadOnlyList<FieldError>? Fields { get; }
    public IReadOnlyList<InvoiceError>? Invoices { get; }
    public IReadOnlyDictionary<string, string>? Context { get; }

    /// <summary>Segundos para la cabecera Retry-After (TOO_MANY_ATTEMPTS).</summary>
    public int? RetryAfterSeconds { get; }
}
