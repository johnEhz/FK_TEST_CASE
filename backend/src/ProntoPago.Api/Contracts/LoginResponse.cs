using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ProntoPago.Application.Auth;

namespace ProntoPago.Api.Contracts;

public sealed record LoginResponse(
    string AccessToken, string TokenType, DateTimeOffset ExpiresAt, string Role, string UserId, string? SupplierId);
