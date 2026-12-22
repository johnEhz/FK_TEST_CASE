using System.ComponentModel.DataAnnotations;

namespace ProntoPago.Api.Contracts;

public sealed record LoginRequest(
    [Required, StringLength(254)] string Email,
    [Required, StringLength(200)] string Password);
