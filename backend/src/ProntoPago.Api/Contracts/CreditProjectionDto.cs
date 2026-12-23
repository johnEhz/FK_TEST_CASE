using System.Text.Json.Serialization;

namespace ProntoPago.Api.Contracts;

/// <summary>ADR-024 y ADR-028. Limit solo en la proyeccion del proveedor; se omite si es nulo.</summary>
public sealed record CreditProjectionDto(
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Limit,
    string AvailableBefore, string AvailableAfter, string Shortfall);