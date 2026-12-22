using System.ComponentModel.DataAnnotations;
using System.Text;
using Microsoft.Extensions.Options;

namespace ProntoPago.Infrastructure.Options;

/// <summary>Costo de PBKDF2. Aparte de AuthOptions para que la semilla no exija la clave de firma.</summary>
public sealed class PasswordHashOptions
{
    [Range(1000, 5_000_000)]
    public int Iterations { get; set; } = 210_000;
}
