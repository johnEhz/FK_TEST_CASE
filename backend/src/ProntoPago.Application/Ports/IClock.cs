namespace ProntoPago.Application.Ports;

/// <summary>Reloj de negocio (ADR-004): fijable por configuración. Decide fecha valor, vigencia, JWT y auditoría.</summary>
public interface IClock
{
    /// <summary>Instante actual con el desfase del negocio (UTC-5).</summary>
    DateTimeOffset Now { get; }

    /// <summary>Fecha de negocio: día local del negocio (cambia a las 00:00 UTC-5).</summary>
    DateOnly BusinessDate { get; }
}
