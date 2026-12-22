using System.ComponentModel.DataAnnotations;
using System.Text;
using Microsoft.Extensions.Options;

namespace ProntoPago.Infrastructure.Options;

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
