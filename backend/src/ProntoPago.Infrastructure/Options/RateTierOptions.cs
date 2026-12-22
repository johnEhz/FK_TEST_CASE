using System.ComponentModel.DataAnnotations;
using System.Text;
using Microsoft.Extensions.Options;

namespace ProntoPago.Infrastructure.Options;

public sealed class RateTierOptions
{
    public int FromDays { get; set; }
    public int ToDays { get; set; }
    public decimal Rate { get; set; }
}
