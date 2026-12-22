using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using ProntoPago.Application.Ports;
using ProntoPago.Infrastructure.Options;

namespace ProntoPago.Infrastructure.Disbursement;

/// <summary>Pausa del trabajador para operaciones que recrean la base (POST /dev/reset).</summary>
public sealed class WorkerGate
{
    public SemaphoreSlim Lock { get; } = new(1, 1);
}
