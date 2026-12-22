using System.Collections.Concurrent;
using System.ComponentModel.DataAnnotations;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;
using ProntoPago.Domain.Errors;
using ProntoPago.Infrastructure.Persistence;

namespace ProntoPago.IntegrationTests;

/// <summary>Escritura de prueba bajo /api/v1 para ejercitar el middleware de idempotencia. Cuenta cuántas veces se ejecuta el efecto.</summary>
[ApiController]
[Route("api/v1/test")]
public sealed class TestEchoController : ControllerBase
{
    public static readonly ConcurrentDictionary<string, int> Effects = new();

    [HttpPost("echo")]
    [Authorize]
    public async Task<IActionResult> Echo(EchoRequest request)
    {
        if (int.TryParse(Request.Headers["X-Delay-Ms"], out var delay))
        {
            await Task.Delay(delay);
        }

        if (request.Name.StartsWith("conflict", StringComparison.Ordinal))
        {
            Effects.AddOrUpdate(request.Name, 1, (_, n) => n + 1);
            throw new ProntoPagoException(ErrorCode.TransitionNotAllowed, "No permitido.");
        }

        if (request.Name.StartsWith("boom", StringComparison.Ordinal))
        {
            throw new InvalidOperationException("detalle interno que no debe filtrarse");
        }

        var count = Effects.AddOrUpdate(request.Name, 1, (_, n) => n + 1);
        return Ok(new { name = request.Name, count });
    }

    [HttpPost("echo2")]
    [Authorize]
    public IActionResult Echo2() => Ok(new { second = true });

    [HttpPost("ops")]
    [Authorize(Roles = "OPERATOR")]
    public IActionResult Ops() => Ok(new { ok = true });
}
