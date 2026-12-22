using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace ProntoPago.Infrastructure.Persistence;

/// <summary>Solo para <c>dotnet ef migrations add</c>. La cadena es un marcador local: no se conecta a nada al generar migraciones.</summary>
public sealed class DesignTimeDbContextFactory : IDesignTimeDbContextFactory<AppDbContext>
{
    public AppDbContext CreateDbContext(string[] args) =>
        new(new DbContextOptionsBuilder<AppDbContext>()
            .UseNpgsql("Host=localhost;Database=prontopago_design;Username=design;Password=design-only").Options);
}