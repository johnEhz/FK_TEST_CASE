using System.ComponentModel.DataAnnotations;
using System.Text;
using Microsoft.Extensions.Options;

namespace ProntoPago.Infrastructure.Options;

public sealed class ClockOptions
{
    public const string ReferenceInstant = "2026-03-02T10:00:00-05:00";

    public ClockMode Mode { get; set; } = ClockMode.System;
    public DateTimeOffset Instant { get; set; } = DateTimeOffset.Parse(ReferenceInstant, System.Globalization.CultureInfo.InvariantCulture);
}
