using System.ComponentModel.DataAnnotations;

namespace ProntoPago.Api.Contracts;

public sealed record SwitchRoleRequest([Required, StringLength(20)] string Role);