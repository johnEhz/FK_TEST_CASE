namespace ProntoPago.Infrastructure.Persistence.Entities;

/// <summary>Estado de los ganchos de desarrollo (ADR-004 punto 10).</summary>
public sealed class DevSettingEntity
{
    public string Key { get; set; } = "";
    public string Value { get; set; } = "";
}