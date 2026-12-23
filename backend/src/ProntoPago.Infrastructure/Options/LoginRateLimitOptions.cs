using System.ComponentModel.DataAnnotations;

namespace ProntoPago.Infrastructure.Options;

public sealed class LoginRateLimitOptions
{
    [Range(1, 1000)]
    public int PermitLimit { get; set; } = 5;

    [Range(1, 3600)]
    public int WindowSeconds { get; set; } = 60;
}