using System.ComponentModel.DataAnnotations;
using System.Text;
using Microsoft.Extensions.Options;

namespace ProntoPago.Infrastructure.Options;

public sealed class BusinessOptions
{
    /// <summary>Zona fija del negocio (ADR-004). Colombia no tiene horario de verano.</summary>
    public TimeSpan UtcOffset { get; set; } = TimeSpan.FromHours(-5);

    /// <summary>Festivos YYYY-MM-DD (Anexo A). Vienen de appsettings.</summary>
    public List<string> Holidays { get; set; } = [];

    /// <summary>Tabla de tasas por plazo (Anexo A, ADR-003). Viene de appsettings.</summary>
    public List<RateTierOptions> RateTable { get; set; } = [];
}
