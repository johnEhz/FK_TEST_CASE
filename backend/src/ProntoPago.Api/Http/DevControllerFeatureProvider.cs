using Microsoft.AspNetCore.Mvc.ApplicationParts;
using Microsoft.AspNetCore.Mvc.Controllers;
using ProntoPago.Api.Controllers;

namespace ProntoPago.Api.Http;

/// <summary>
/// ADR-014 punto 10 y ADR-021 punto 6: las rutas /dev y /auth/demo-users solo existen con Development y Dev:EnableHooks. Si no, el controlador no se registra:
/// responde 404 y no aparece en /openapi/v1.json.
/// </summary>
public sealed class DevControllerFeatureProvider(Func<bool> enabled) : IApplicationFeatureProvider<ControllerFeature>
{
    public void PopulateFeature(IEnumerable<ApplicationPart> parts, ControllerFeature feature)
    {
        if (enabled())
        {
            return;
        }

        foreach (var type in feature.Controllers.Where(t => t.AsType() == typeof(DevController) || t.AsType() == typeof(DemoUsersController)).ToList())
        {
            feature.Controllers.Remove(type);
        }
    }
}