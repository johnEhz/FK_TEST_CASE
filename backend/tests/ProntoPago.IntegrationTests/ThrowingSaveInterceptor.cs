using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace ProntoPago.IntegrationTests;

/// <summary>Hace fallar cada SaveChanges con un <see cref="DbUpdateException"/> que no es de unicidad (simula conexion cortada o tiempo agotado).</summary>
public sealed class ThrowingSaveInterceptor : SaveChangesInterceptor
{
    public override ValueTask<InterceptionResult<int>> SavingChangesAsync(DbContextEventData eventData,
        InterceptionResult<int> result, CancellationToken cancellationToken = default) =>
        throw new DbUpdateException("fallo simulado", new TimeoutException("sin respuesta"));
}
