using System.Text;
using System.Text.RegularExpressions;
using Microsoft.Extensions.Options;
using ProntoPago.Application.Idempotency;
using ProntoPago.Application.Ports;
using ProntoPago.Domain.Errors;
using ProntoPago.Infrastructure.Options;

namespace ProntoPago.Api.Http;

/// <summary>
/// RN-18 / ADR-006. Va después de autenticación y autorización (un 401 o 403 no consume la clave).
/// Registra la clave de forma atómica antes del efecto, guarda la respuesta y repite la guardada.
/// La respuesta de las escrituras con efectos se guarda como COMPLETED dentro de la transacción de los efectos
/// (IIdempotencyScope, ADR-006 punto 6). Lo que este middleware guarda al final solo cubre respuestas sin efectos
/// (errores de negocio 409 y 422 con rollback); si la fila ya está COMPLETED no cambia nada.
/// shortcut: el bloqueo de LockSeconds no se renueva; una solicitud más lenta puede ser retomada por otra idéntica (M-02).
/// Renovar locked_until durante la ejecución si algún caso de uso se acerca a ese tiempo.
/// </summary>
public sealed partial class IdempotencyMiddleware(
    RequestDelegate next,
    TimeProvider systemClock,
    IOptions<IdempotencyOptions> options,
    ILogger<IdempotencyMiddleware> logger)
{
    public const string KeyHeader = "Idempotency-Key";
    public const string ReplayedHeader = "Idempotent-Replayed";
    private const int MaxBodyBytes = 1_048_576;
    private const int MaxTakeAttempts = 5;

    [GeneratedRegex("^[A-Za-z0-9._:-]{8,128}$")]
    private static partial Regex ValidKey();

    public async Task InvokeAsync(HttpContext context, IIdempotencyStore store, IIdempotencyScope scope)
    {
        if (!Applies(context))
        {
            await next(context);
            return;
        }

        var caller = context.User.FindFirst("sub")?.Value;
        if (caller is null)
        {
            // Falla cerrado: una escritura autenticada sin identidad no se ejecuta sin idempotencia (B-01).
            throw new ProntoPagoException(ErrorCode.Unauthenticated, "Se requiere un token válido.");
        }

        var key = ReadKey(context);
        var body = await ReadBodyAsync(context);
        var hash = RequestHasher.Hash(context.Request.Method, context.Request.Path.Value ?? "", body);
        var ct = context.RequestAborted;
        var cfg = options.Value;

        for (var attempt = 0; attempt < MaxTakeAttempts; attempt++)
        {
            var now = systemClock.GetUtcNow();
            var won = await store.TryBeginAsync(caller, key, hash, ErrorWriter.CorrelationOf(context), now,
                now.AddSeconds(cfg.LockSeconds), now.AddHours(cfg.RetentionHours), ct);
            if (won)
            {
                await ExecuteAsync(context, store, scope, caller, key);
                return;
            }

            var existing = await store.GetAsync(caller, key, ct);
            if (existing is null)
            {
                continue; // el ganador falló y liberó la clave: se intenta de nuevo como ganador
            }

            if (existing.RequestHash != hash)
            {
                throw new ProntoPagoException(ErrorCode.IdempotencyKeyReused, "La clave ya se usó con otro contenido.");
            }

            if (existing.Status == IdempotencyStatus.Completed)
            {
                await ReplayAsync(context, existing);
                return;
            }

            if (existing.LockedUntil < now)
            {
                // Clave huérfana: el ganador murió sin guardar la respuesta (ADR-006 punto 8).
                if (await store.TryTakeOverAsync(caller, key, hash, now, now.AddSeconds(cfg.LockSeconds), ct))
                {
                    await ExecuteAsync(context, store, scope, caller, key);
                    return;
                }

                continue;
            }

            var done = await WaitAsync(store, caller, key, cfg, ct);
            if (done is not null)
            {
                await ReplayAsync(context, done);
                return;
            }

            if (await store.GetAsync(caller, key, ct) is not null)
            {
                throw new ProntoPagoException(ErrorCode.RequestInProgress, "La solicitud idéntica sigue en proceso.");
            }
        }

        throw new ProntoPagoException(ErrorCode.RequestInProgress, "La solicitud idéntica sigue en proceso.");
    }

    private static bool Applies(HttpContext context)
    {
        var method = context.Request.Method;
        var path = context.Request.Path;
        return context.GetEndpoint() is not null
            && (HttpMethods.IsPost(method) || HttpMethods.IsPut(method) || HttpMethods.IsPatch(method) || HttpMethods.IsDelete(method))
            && path.StartsWithSegments("/api/v1")
            && !path.StartsWithSegments("/api/v1/auth/login") // SUP-11: el ingreso no lleva clave
            && !path.StartsWithSegments("/api/v1/auth/switch-role") // ADR-021: solo emite un token
            && !path.StartsWithSegments("/api/v1/invoices/selection-summary"); // ADR-028: POST de solo lectura, no escribe
    }

    private static string ReadKey(HttpContext context)
    {
        var values = context.Request.Headers[KeyHeader];
        if (values.Count == 0 || string.IsNullOrWhiteSpace(values[0]))
        {
            throw new ProntoPagoException(ErrorCode.IdempotencyKeyRequired, "Falta la cabecera Idempotency-Key.");
        }

        if (values.Count > 1 || !ValidKey().IsMatch(values[0]!))
        {
            throw new ProntoPagoException(ErrorCode.ValidationError, "La solicitud tiene datos inválidos.",
                fields: [new FieldError(KeyHeader, "INVALID_FORMAT", "Use entre 8 y 128 caracteres: letras, números, . _ : -")]);
        }

        return values[0]!;
    }

    private static async Task<byte[]> ReadBodyAsync(HttpContext context)
    {
        context.Request.EnableBuffering();
        using var buffer = new MemoryStream();
        var chunk = new byte[8192];
        int read;
        while ((read = await context.Request.Body.ReadAsync(chunk, context.RequestAborted)) > 0)
        {
            buffer.Write(chunk, 0, read);
            if (buffer.Length > MaxBodyBytes)
            {
                throw new ProntoPagoException(ErrorCode.ValidationError, "El cuerpo es demasiado grande.");
            }
        }

        context.Request.Body.Position = 0;
        return buffer.ToArray();
    }

    private async Task ExecuteAsync(HttpContext context, IIdempotencyStore store, IIdempotencyScope scope, string caller, string key)
    {
        scope.Begin(caller, key);
        var original = context.Response.Body;
        await using var buffer = new MemoryStream();
        context.Response.Body = buffer;
        var store2xxOr4xxBusiness = false;
        try
        {
            try
            {
                await next(context);
            }
            catch (ProntoPagoException ex)
            {
                await ErrorWriter.WriteAsync(context, ex);
            }

            var status = context.Response.StatusCode;
            store2xxOr4xxBusiness = status is >= 200 and < 300 or 409 or 422;
            if (store2xxOr4xxBusiness)
            {
                await store.CompleteAsync(caller, key, status, Encoding.UTF8.GetString(buffer.ToArray()), CancellationToken.None);
            }
            else
            {
                // 400, 404 y 5xx liberan la clave para poder corregir y reintentar (ADR-006 punto 9).
                await store.ReleaseAsync(caller, key, CancellationToken.None);
            }
        }
        catch (Exception ex) when (ex is not IdempotencyKeyLostException)
        {
            // B-03: si otra solicitud retomo la clave no se libera (ya no es nuestra).
            await store.ReleaseAsync(caller, key, CancellationToken.None);
            throw;
        }
        finally
        {
            context.Response.Body = original;
        }

        if (!context.Response.HasStarted)
        {
            buffer.Position = 0;
            await buffer.CopyToAsync(original, CancellationToken.None);
        }

        logger.LogDebug("Idempotency-Key procesada con estado {Status}", context.Response.StatusCode);
    }

    private static async Task ReplayAsync(HttpContext context, IdempotencyRecord record)
    {
        context.Response.StatusCode = record.ResponseStatus ?? StatusCodes.Status200OK;
        context.Response.ContentType = "application/json; charset=utf-8";
        context.Response.Headers[ReplayedHeader] = "true";
        await context.Response.WriteAsync(record.ResponseBody ?? string.Empty, context.RequestAborted);
    }

    /// <summary>Espera hasta WaitSeconds a que la solicitud en curso termine. Null si no llegó o si la fila desapareció.</summary>
    private async Task<IdempotencyRecord?> WaitAsync(IIdempotencyStore store, string caller, string key,
        IdempotencyOptions cfg, CancellationToken ct)
    {
        var deadline = systemClock.GetUtcNow().AddSeconds(cfg.WaitSeconds);
        while (systemClock.GetUtcNow() < deadline)
        {
            await Task.Delay(TimeSpan.FromMilliseconds(cfg.PollMilliseconds), systemClock, ct);
            var current = await store.GetAsync(caller, key, ct);
            if (current is null)
            {
                return null;
            }

            if (current.Status == IdempotencyStatus.Completed)
            {
                return current;
            }
        }

        return null;
    }
}

