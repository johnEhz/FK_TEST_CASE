using Microsoft.Extensions.DependencyInjection;
using ProntoPago.Application.Auth;
using ProntoPago.Application.Credit;
using ProntoPago.Application.Invoices;
using ProntoPago.Application.Negotiations;
using ProntoPago.Application.Pdf;

namespace ProntoPago.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        services.AddScoped<AuthService>();
        services.AddScoped<InvoiceQueryService>();
        services.AddScoped<CreditImpactService>();
        services.AddScoped<InvoiceSelectionService>();
        services.AddScoped<SimulateService>();
        services.AddScoped<CreditService>();
        services.AddScoped<NegotiationService>();
        services.AddScoped<INegotiationPdfService, NegotiationPdfService>();
        return services;
    }
}
