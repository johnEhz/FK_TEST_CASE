using System.Security.Claims;
using ProntoPago.Domain.Errors;

namespace ProntoPago.Api.Extensions;

/// <summary>Datos del token JWT. El rol y el proveedor salen siempre del token, nunca del cuerpo (RN-19).</summary>
public static class ClaimsPrincipalExtensions
{
    public static string Role(this ClaimsPrincipal user) => user.FindFirst("role")?.Value ?? string.Empty;

    public static string UserId(this ClaimsPrincipal user) => user.FindFirst("sub")?.Value ?? string.Empty;

    public static string? SupplierId(this ClaimsPrincipal user) => user.FindFirst("supplier_id")?.Value;

    /// <summary>Para rutas de proveedor. Un token sin proveedor no tiene permiso.</summary>
    public static string RequiredSupplierId(this ClaimsPrincipal user) =>
        user.SupplierId() ?? throw new ProntoPagoException(ErrorCode.Forbidden, "No tiene permiso para esta operación.");
}