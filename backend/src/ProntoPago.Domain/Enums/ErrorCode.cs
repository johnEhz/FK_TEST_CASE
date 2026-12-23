namespace ProntoPago.Domain.Errors;

/// <summary>Códigos estables de docs/api/errors.md. El nombre en JSON es el literal de la tabla.</summary>
public enum ErrorCode
{
    ValidationError,
    Unauthenticated,
    Forbidden,
    RoleNotAssigned,
    NotFound,
    InvoicesNotEligible,
    InsufficientCredit,
    QuoteExpired,
    TransitionNotAllowed,
    IdempotencyKeyRequired,
    IdempotencyKeyReused,
    RequestInProgress,
    TooManyAttempts,
    ExportTooLarge,
    InternalError,
}
