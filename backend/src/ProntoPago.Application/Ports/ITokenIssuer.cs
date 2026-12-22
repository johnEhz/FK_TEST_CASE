namespace ProntoPago.Application.Ports;

public interface ITokenIssuer
{
    IssuedToken Issue(string userId, string role, string? supplierId);
}
