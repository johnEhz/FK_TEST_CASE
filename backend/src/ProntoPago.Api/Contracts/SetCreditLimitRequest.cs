using System.Text.Json.Serialization;

namespace ProntoPago.Api.Contracts;

/// <summary>RF-X1. <c>limit</c> es obligatorio en el cuerpo; nulo quita el límite.</summary>
public sealed record SetCreditLimitRequest([property: JsonRequired] string? Limit);
