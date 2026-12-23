namespace ProntoPago.Application.Ports;

/// <summary>ADR-024 / SEC-EMAIL: limita los intentos de POST /auth/login por IP y por correo normalizado.</summary>
public interface ILoginRateLimiter
{
    /// <summary>
    /// Cuenta un intento para la IP y para el correo, exista o no la cuenta. Devuelve null si cabe en el limite o los segundos
    /// que faltan para que se abra la ventana (Retry-After).
    /// </summary>
    int? Hit(string ip, string normalizedEmail);
}