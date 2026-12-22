namespace ProntoPago.Domain.Calendar;

/// <summary>RN-02 y RN-03. Lunes a viernes, sin los festivos configurados.</summary>
public sealed class BusinessCalendar(IEnumerable<DateOnly> holidays)
{
    private readonly HashSet<DateOnly> _holidays = holidays.ToHashSet();

    public bool IsBusinessDay(DateOnly date) =>
        date.DayOfWeek is not (DayOfWeek.Saturday or DayOfWeek.Sunday) && !_holidays.Contains(date);

    /// <summary>Hoy si es día hábil; si no, el siguiente día hábil.</summary>
    public DateOnly ValueDate(DateOnly today)
    {
        var d = today;
        while (!IsBusinessDay(d))
        {
            d = d.AddDays(1);
        }

        return d;
    }

    /// <summary>Días calendario entre la fecha valor y el vencimiento. Puede ser cero o negativo.</summary>
    public static int TermDays(DateOnly valueDate, DateOnly dueDate) => dueDate.DayNumber - valueDate.DayNumber;
}
