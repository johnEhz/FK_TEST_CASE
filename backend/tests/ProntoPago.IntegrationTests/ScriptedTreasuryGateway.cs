using ProntoPago.Application.Ports;

namespace ProntoPago.IntegrationTests;

/// <summary>Tesorería falsa guionada: permite una consulta que no responde y una caída del trabajador tras pagar.</summary>
public sealed class ScriptedTreasuryGateway : ITreasuryGateway
{
    private int _payCalls;

    public bool QueryTimesOut { get; set; }

    public bool Paid { get; set; }

    /// <summary>Paga y luego lanza una excepción inesperada: simula que el proceso muere tras PayAsync y antes de registrar.</summary>
    public bool CrashAfterPaying { get; set; }

    public int PayCalls => _payCalls;

    public Task<PaymentResult> PayAsync(string reference, string negotiationId, string supplierId, decimal amount, CancellationToken ct)
    {
        Interlocked.Increment(ref _payCalls);
        Paid = true;
        return CrashAfterPaying
            ? throw new InvalidOperationException("caída simulada del proceso")
            : Task.FromResult(PaymentResult.Paid);
    }

    public Task<PaymentStatus> GetPaymentAsync(string reference, CancellationToken ct) =>
        QueryTimesOut
            ? throw new TreasuryTimeoutException("sin respuesta")
            : Task.FromResult(Paid ? PaymentStatus.Paid : PaymentStatus.NotFound);
}
