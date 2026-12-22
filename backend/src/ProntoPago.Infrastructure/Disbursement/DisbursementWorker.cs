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

/// <summary>
/// Sondea el outbox cada Worker:PollMilliseconds (ADR-007). Un solo hilo por instancia. También barre QUOTED a EXPIRED.
/// shortcut: sin renovación del arrendamiento, renovarlo si la tesorería real tarda más que Worker:LeaseSeconds.
/// </summary>
public sealed class DisbursementWorker(
    IServiceScopeFactory scopes, WorkerGate gate, TimeProvider system, IOptions<WorkerOptions> options,
    ILogger<DisbursementWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stop)
    {
        var settings = options.Value;
        if (!settings.Enabled)
        {
            logger.LogInformation("Trabajador de desembolso desactivado (Worker:Enabled = false).");
            return;
        }

        var workerId = Guid.NewGuid().ToString("N");
        var nextSweep = DateTimeOffset.MinValue;
        while (!stop.IsCancellationRequested)
        {
            var worked = false;
            try
            {
                await gate.Lock.WaitAsync(stop);
                try
                {
                    using var scope = scopes.CreateScope();
                    worked = await scope.ServiceProvider.GetRequiredService<DisbursementProcessor>().RunOnceAsync(workerId, stop);
                    if (system.GetUtcNow() >= nextSweep)
                    {
                        nextSweep = system.GetUtcNow().AddSeconds(settings.SweepSeconds);
                        var clock = scope.ServiceProvider.GetRequiredService<IClock>();
                        await scope.ServiceProvider.GetRequiredService<INegotiationOperations>()
                            .SweepExpiredAsync(clock.Now, "worker-" + Guid.NewGuid().ToString("N"), stop);
                    }
                }
                finally
                {
                    gate.Lock.Release();
                }
            }
            catch (OperationCanceledException) when (stop.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                // El mensaje queda con su arrendamiento: vence y se retoma (ADR-009).
                logger.LogError(ex, "Error procesando el outbox; se reintenta cuando venza el arrendamiento.");
            }

            if (!worked)
            {
                try
                {
                    await Task.Delay(settings.PollMilliseconds, stop);
                }
                catch (OperationCanceledException)
                {
                    break;
                }
            }
        }
    }
}
