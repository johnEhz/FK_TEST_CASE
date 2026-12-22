using ProntoPago.Infrastructure.Options;

namespace ProntoPago.Infrastructure.Dev;

/// <summary>Modo e instante del reloj de negocio después de aplicar PUT /dev/clock.</summary>
public sealed record ClockView(ClockMode Mode, DateTimeOffset Now);
