using System.ComponentModel.DataAnnotations;

namespace ProntoPago.Api.Contracts;

/// <summary>Role es una seleccion opcional que el servidor valida contra los roles guardados (ADR-021 punto 7).</summary>
public sealed record LoginRequest(
    [Required, StringLength(254), EmailAddress] string Email,
    [Required, StringLength(200)] string Password,
    [StringLength(20)] string? Role = null);