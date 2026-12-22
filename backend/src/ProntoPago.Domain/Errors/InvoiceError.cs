namespace ProntoPago.Domain.Errors;

public sealed record InvoiceError(string InvoiceId, string Code, string Message);
