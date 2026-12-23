using Microsoft.Extensions.Options;
using ProntoPago.Application.Ports;
using ProntoPago.Infrastructure.Options;

namespace ProntoPago.Infrastructure.Security;

/// <summary>
/// Ventana fija por IP y por correo (ADR-024). Usa el TimeProvider del sistema inyectado, no el reloj de negocio fijable:
/// con la hora congelada la ventana nunca se abriria.
/// // shortcut: en memoria, no compartido entre instancias; con varias instancias cada una cuenta por separado.
/// </summary>
public sealed class InMemoryLoginRateLimiter(TimeProvider time, IOptions<LoginRateLimitOptions> options) : ILoginRateLimiter
{
    private const int PruneThreshold = 10_000;

    private readonly object _gate = new();
    private readonly Dictionary<string, Window> _windows = new(StringComparer.Ordinal);

    public int? Hit(string ip, string normalizedEmail)
    {
        var opts = options.Value;
        var now = time.GetUtcNow();
        var length = TimeSpan.FromSeconds(opts.WindowSeconds);
        lock (_gate)
        {
            if (_windows.Count > PruneThreshold)
            {
                foreach (var key in _windows.Where(w => w.Value.Start + length <= now).Select(w => w.Key).ToList())
                {
                    _windows.Remove(key);
                }
            }

            // Se cuentan los dos, siempre: un atacante no libera el limite de la IP agotando el del correo.
            var wait = Math.Max(Count("ip:" + ip, now, length, opts.PermitLimit), Count("email:" + normalizedEmail, now, length, opts.PermitLimit));
            return wait > 0 ? wait : null;
        }
    }

    // Devuelve 0 si cabe, o los segundos que faltan para que termine la ventana.
    private int Count(string key, DateTimeOffset now, TimeSpan length, int limit)
    {
        if (!_windows.TryGetValue(key, out var window) || window.Start + length <= now)
        {
            window = new Window(now, 0);
        }

        window = window with { Count = window.Count + 1 };
        _windows[key] = window;
        return window.Count <= limit ? 0 : Math.Max(1, (int)Math.Ceiling((window.Start + length - now).TotalSeconds));
    }

    private readonly record struct Window(DateTimeOffset Start, int Count);
}