using Microsoft.EntityFrameworkCore;
using ProntoPago.Application.Ports;

namespace ProntoPago.Infrastructure.Persistence;

/// <summary>Guarda la respuesta usando el mismo DbContext (y por tanto la misma transacción) que los efectos.</summary>
public sealed class EfIdempotencyScope(EfIdempotencyStore store) : IIdempotencyScope
{
    private string? _caller;
    private string? _key;

    public bool IsActive => _caller is not null;

    public void Begin(string callerId, string key) => (_caller, _key) = (callerId, key);

    /// <summary>Falla si la fila ya no está IN_PROGRESS (otra solicitud la tomó): la transacción de los efectos se revierte.</summary>
    public async Task CompleteAsync(int responseStatus, string responseBody, CancellationToken ct)
    {
        if (!await store.TryCompleteAsync(_caller!, _key!, responseStatus, responseBody, ct))
        {
            throw new InvalidOperationException("La clave de idempotencia ya no está en curso; se revierte la operación.");
        }
    }
}
