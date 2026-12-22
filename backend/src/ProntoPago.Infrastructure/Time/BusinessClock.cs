using Microsoft.Extensions.Options;
using ProntoPago.Application.Ports;
using ProntoPago.Infrastructure.Options;

namespace ProntoPago.Infrastructure.Time;

/// <summary>Reloj de negocio sobre <see cref="TimeProvider"/> (el reloj del sistema, que las pruebas pueden sustituir).</summary>
public sealed class BusinessClock : IClock
{
    private readonly TimeProvider _system;
    private readonly ClockOptions _clock;
    private readonly TimeSpan _offset;
    private DateTimeOffset _startedAt;

    public BusinessClock(TimeProvider system, IOptions<ClockOptions> clock, IOptions<BusinessOptions> business)
    {
        _system = system;
        _clock = clock.Value;
        _offset = business.Value.UtcOffset;
        _startedAt = system.GetUtcNow();
    }

    public DateTimeOffset Now => (_clock.Mode switch
    {
        ClockMode.Frozen => _clock.Instant,
        ClockMode.Running => _clock.Instant + (_system.GetUtcNow() - _startedAt),
        _ => _system.GetUtcNow(),
    }).ToOffset(_offset);

    /// <summary>Gancho de desarrollo (PUT /dev/clock). shortcut: vive en memoria de esta instancia; persistirlo si hay varias.</summary>
    public void Set(ClockMode mode, DateTimeOffset instant)
    {
        _clock.Mode = mode;
        _clock.Instant = instant;
        _startedAt = _system.GetUtcNow();
    }

    public DateOnly BusinessDate => DateOnly.FromDateTime(Now.DateTime);
}
