using Microsoft.Extensions.DependencyInjection;
using ProntoPago.Application.Auth;

namespace ProntoPago.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        services.AddScoped<AuthService>();
        return services;
    }
}
