using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ProntoPago.Application.Auth;

namespace ProntoPago.Api.Contracts;

public sealed record LoginRequest(
    [Required, StringLength(254)] string Email,
    [Required, StringLength(200)] string Password);
