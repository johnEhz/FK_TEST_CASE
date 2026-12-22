using System.ComponentModel.DataAnnotations;
using System.Text;
using Microsoft.Extensions.Options;

namespace ProntoPago.Infrastructure.Options;

public sealed class SeedOptions
{
    /// <summary>Viene de PRONTOPAGO_SEED_PASSWORD (o Seed__Password).</summary>
    public string? Password { get; set; }
}
