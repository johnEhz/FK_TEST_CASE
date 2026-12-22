using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using ProntoPago.Application.Ports;
using ProntoPago.Infrastructure.Options;

namespace ProntoPago.Infrastructure.Security;

/// <summary>JWT HS256 (ADR-012). Usa el reloj de negocio para iat y exp.</summary>
public sealed class JwtTokenIssuer(IClock clock, IOptions<AuthOptions> options) : ITokenIssuer
{
    public IssuedToken Issue(string userId, string role, string? supplierId)
    {
        var auth = options.Value;
        var now = clock.Now;
        var expires = now.AddMinutes(auth.TokenMinutes);

        var claims = new List<Claim>
        {
            new("sub", userId),
            new("role", role),
            new("jti", Guid.NewGuid().ToString("N")),
        };
        if (supplierId is not null)
        {
            claims.Add(new Claim("supplier_id", supplierId));
        }

        var descriptor = new SecurityTokenDescriptor
        {
            Subject = new ClaimsIdentity(claims),
            Issuer = AuthOptions.Issuer,
            Audience = AuthOptions.Audience,
            NotBefore = now.UtcDateTime,
            IssuedAt = now.UtcDateTime,
            Expires = expires.UtcDateTime,
            SigningCredentials = new SigningCredentials(
                new SymmetricSecurityKey(auth.SigningKeyBytes), SecurityAlgorithms.HmacSha256),
        };

        var handler = new JwtSecurityTokenHandler { SetDefaultTimesOnTokenCreation = false };
        return new IssuedToken(handler.WriteToken(handler.CreateToken(descriptor)), expires);
    }
}
