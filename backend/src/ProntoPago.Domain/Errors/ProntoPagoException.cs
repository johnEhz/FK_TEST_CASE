namespace ProntoPago.Domain.Errors;

public sealed record FieldError(string Field, string Code, string Message);

public sealed record InvoiceError(string InvoiceId, string Code, string Message);

/// <summary>Error de negocio o de entrada que el manejador global traduce al formato estable.</summary>
public sealed class ProntoPagoException : Exception
{
    public ProntoPagoException(
        ErrorCode code,
        string message,
        IReadOnlyList<FieldError>? fields = null,
        IReadOnlyList<InvoiceError>? invoices = null,
        IReadOnlyDictionary<string, string>? context = null)
        : base(message)
    {
        Code = code;
        Fields = fields;
        Invoices = invoices;
        Context = context;
    }

    public ErrorCode Code { get; }
    public IReadOnlyList<FieldError>? Fields { get; }
    public IReadOnlyList<InvoiceError>? Invoices { get; }
    public IReadOnlyDictionary<string, string>? Context { get; }
}
