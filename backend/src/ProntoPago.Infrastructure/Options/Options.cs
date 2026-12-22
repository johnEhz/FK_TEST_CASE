using System.ComponentModel.DataAnnotations;
using System.Text;
using Microsoft.Extensions.Options;

namespace ProntoPago.Infrastructure.Options;

public enum ClockMode
{
    System,
    Frozen,
    Running,
}

public sealed class ClockOptions
{
    public const string ReferenceInstant = "2026-03-02T10:00:00-05:00";

    public ClockMode Mode { get; set; } = ClockMode.System;
    public DateTimeOffset Instant { get; set; } = DateTimeOffset.Parse(ReferenceInstant, System.Globalization.CultureInfo.InvariantCulture);
}

public sealed class BusinessOptions
{
    /// <summary>Zona fija del negocio (ADR-004). Colombia no tiene horario de verano.</summary>
    public TimeSpan UtcOffset { get; set; } = TimeSpan.FromHours(-5);

    /// <summary>Festivos YYYY-MM-DD (Anexo A). Vienen de appsettings.</summary>
    public List<string> Holidays { get; set; } = [];

    /// <summary>Tabla de tasas por plazo (Anexo A, ADR-003). Viene de appsettings.</summary>
    public List<RateTierOptions> RateTable { get; set; } = [];
}

public sealed class RateTierOptions
{
    public int FromDays { get; set; }
    public int ToDays { get; set; }
    public decimal Rate { get; set; }
}

public sealed class QuoteOptions
{
    [Range(1, 1440)]
    public int TtlMinutes { get; set; } = 15;
}

public sealed class AuthOptions
{
    public const string Issuer = "prontopago";
    public const string Audience = "prontopago-api";
    public const int MinKeyBytes = 32;

    /// <summary>Viene de PRONTOPAGO_JWT_SIGNING_KEY (o Auth__SigningKey). Nunca de un archivo versionado.</summary>
    public string? SigningKey { get; set; }

    [Range(1, 1440)]
    public int TokenMinutes { get; set; } = 60;

    public byte[] SigningKeyBytes => Encoding.UTF8.GetBytes(SigningKey ?? string.Empty);
}

/// <summary>Costo de PBKDF2. Aparte de AuthOptions para que la semilla no exija la clave de firma.</summary>
public sealed class PasswordHashOptions
{
    [Range(1000, 5_000_000)]
    public int Iterations { get; set; } = 210_000;
}

public sealed class SeedOptions
{
    /// <summary>Viene de PRONTOPAGO_SEED_PASSWORD (o Seed__Password).</summary>
    public string? Password { get; set; }
}

public sealed class IdempotencyOptions
{
    [Range(24, 24 * 30)]
    public int RetentionHours { get; set; } = 24;

    [Range(1, 600)]
    public int LockSeconds { get; set; } = 60;

    [Range(0, 60)]
    public int WaitSeconds { get; set; } = 5;

    [Range(10, 5000)]
    public int PollMilliseconds { get; set; } = 100;
}

public sealed class AuthOptionsValidator : IValidateOptions<AuthOptions>
{
    public ValidateOptionsResult Validate(string? name, AuthOptions options) =>
        options.SigningKeyBytes.Length >= AuthOptions.MinKeyBytes
            ? ValidateOptionsResult.Success
            : ValidateOptionsResult.Fail(
                $"Falta PRONTOPAGO_JWT_SIGNING_KEY o tiene menos de {AuthOptions.MinKeyBytes} bytes.");
}



