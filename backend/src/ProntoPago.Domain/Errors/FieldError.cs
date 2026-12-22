namespace ProntoPago.Domain.Errors;

public sealed record FieldError(string Field, string Code, string Message);
