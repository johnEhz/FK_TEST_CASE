using ProntoPago.Domain.Errors;

namespace ProntoPago.Domain.Negotiations;

/// <summary>Errores de negocio de las negociaciones. Un recurso ajeno es idéntico a uno inexistente (ES-11).</summary>
public static class NegotiationErrors
{
    public static ProntoPagoException NotFound() =>
        new(ErrorCode.NotFound, "Recurso no encontrado.");

    public static ProntoPagoException QuoteExpired() =>
        new(ErrorCode.QuoteExpired, "La cotización venció. Simule de nuevo.");

    public static ProntoPagoException TransitionNotAllowed(string action, string currentStatus) =>
        new(ErrorCode.TransitionNotAllowed, "La acción no está permitida en el estado actual.",
            context: new Dictionary<string, string> { ["action"] = action, ["currentStatus"] = currentStatus });

    /// <summary>SUP-13: cerrar con pago aplicado o sin confirmar (<paramref name="reason"/> = PAYMENT_APPLIED o PAYMENT_UNCONFIRMED).</summary>
    public static ProntoPagoException CloseBlocked(string currentStatus, string reason) =>
        new(ErrorCode.TransitionNotAllowed, "La acción no está permitida: el pago de la referencia no está descartado.",
            context: new Dictionary<string, string>
            {
                ["action"] = NegotiationActions.Close, ["currentStatus"] = currentStatus, ["reason"] = reason,
            });

    public static ProntoPagoException InsufficientCredit(string scope) =>
        new(ErrorCode.InsufficientCredit, "El cupo disponible no alcanza para confirmar esta negociación.",
            context: new Dictionary<string, string> { ["scope"] = scope });

    /// <summary>ADR-025: el PDF global admite como máximo <paramref name="limit"/> negociaciones.</summary>
    public static ProntoPagoException ExportTooLarge(int limit, int count) =>
        new(ErrorCode.ExportTooLarge, "El listado tiene más negociaciones que el máximo permitido para un PDF. Filtre por estado.",
            context: new Dictionary<string, string>
            {
                ["limit"] = limit.ToString(System.Globalization.CultureInfo.InvariantCulture),
                ["count"] = count.ToString(System.Globalization.CultureInfo.InvariantCulture),
            });}
