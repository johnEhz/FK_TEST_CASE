using System.ComponentModel.DataAnnotations;
using System.Text;
using Microsoft.Extensions.Options;

namespace ProntoPago.Infrastructure.Options;

public sealed class QuoteOptions
{
    [Range(1, 1440)]
    public int TtlMinutes { get; set; } = 15;
}
