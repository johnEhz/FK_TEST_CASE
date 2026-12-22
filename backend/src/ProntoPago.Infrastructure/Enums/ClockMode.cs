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
