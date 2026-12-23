using ProntoPago.Application.Ports;

namespace ProntoPago.Infrastructure.Pdf;

/// <summary>Una frase corta en espanol por evento de la linea de tiempo. Nunca imprime los tipos internos (STATE_CHANGE, CREDIT_MOVEMENT).</summary>
public static class PdfTimelineText
{
    private const int Max = 110;

    public static string Phrase(TimelineEvent e)
    {
        var text = string.IsNullOrWhiteSpace(e.Note) ? Fallback(e) : PdfText.Clip(e.Note.Trim(), Max);
        if (e.Attempt is { } attempt && attempt > 0)
        {
            text += $" (intento {attempt})";
        }

        if (e.Amount is { } amount && e.CreditMovement is not null)
        {
            text += $": {PdfText.Money(amount)}";
        }

        return text;
    }

    private static string Fallback(TimelineEvent e) => e.Type switch
    {
        "STATE_CHANGE" => e.ToStatus is null ? "Cambio de estado" : $"Estado: {PdfStatus.Label(e.ToStatus)}",
        "CREDIT_MOVEMENT" => e.CreditMovement == "RESERVE" ? "Cupo reservado" : e.CreditMovement == "USE" ? "Cupo utilizado" : "Cupo liberado",
        "PAYMENT_ATTEMPT" => "Intento de pago",
        "TREASURY_QUERY" => "Consulta a tesorería",
        "AMBIGUITY_DETECTED" => "Resultado de pago desconocido",
        "AMBIGUITY_RESOLVED" => "Resultado de pago aclarado",
        "RESUMED_AFTER_RESTART" => "Desembolso retomado tras reinicio",
        _ => "Evento registrado",
    };
}