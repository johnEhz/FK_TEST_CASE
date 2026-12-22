using System.ComponentModel.DataAnnotations;
using System.Text;
using Microsoft.Extensions.Options;

namespace ProntoPago.Infrastructure.Options;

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
