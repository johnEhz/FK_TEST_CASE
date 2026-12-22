using ProntoPago.Infrastructure.Persistence.Entities;
using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using ProntoPago.Application.Ports;
using ProntoPago.Domain;
using ProntoPago.Infrastructure.Options;

namespace ProntoPago.Infrastructure.Persistence;

/// <summary>Migra y carga el Anexo A. Es idempotente: si el pagador ya existe no toca nada.</summary>
public sealed class DatabaseSeeder(
    AppDbContext db, IPasswordHasher hasher, IOptions<SeedOptions> options, ILogger<DatabaseSeeder> logger)
{
    public async Task<bool> MigrateAndSeedAsync(CancellationToken ct)
    {
        await db.Database.MigrateAsync(ct);
        if (await db.Payers.AnyAsync(ct))
        {
            // Una base creada antes de ADR-021 no tiene al usuario mixto: se agrega sin tocar nada mas.
            if (await AddMissingUsersAsync(ct))
            {
                logger.LogInformation("Se agregaron usuarios de la semilla que faltaban.");
                return true;
            }

            logger.LogInformation("La base ya tiene datos; la semilla no se aplica de nuevo.");
            return false;
        }

        var password = options.Value.Password;
        if (!IsValid(password))
        {
            throw new InvalidOperationException(
                "Defina PRONTOPAGO_SEED_PASSWORD (mínimo 8 caracteres) para cargar la semilla.");
        }

        var hash = hasher.Hash(password!);
        db.Payers.Add(new PayerEntity { Id = "P-001", Name = "Corporación Ancla Demo S.A.", LimitCents = 5_000_000 });
        db.Suppliers.AddRange(
            new SupplierEntity { Id = "S-001", PayerId = "P-001", Name = "Proveedor Andino Demo S.A." },
            new SupplierEntity { Id = "S-002", PayerId = "P-001", Name = "Distribuciones Litoral Demo Cía. Ltda." });
        await db.SaveChangesAsync(ct); // proveedores antes que usuarios y facturas (FK)

        db.Users.AddRange(SeedUsers(hash));

        db.Invoices.AddRange(
            Inv("INV-001", "S-001", 10_000.00m, "2026-04-16"),
            Inv("INV-002", "S-001", 2_500.50m, "2026-04-01"),
            Inv("INV-003", "S-001", 1_006.00m, "2026-04-01"),
            Inv("INV-004", "S-001", 200.00m, "2026-03-12"),
            Inv("INV-005", "S-001", 8_000.00m, "2026-03-06"),
            Inv("INV-006", "S-001", 5_000.00m, "2026-09-30"),
            Inv("INV-007", "S-001", 3_000.00m, "2026-05-15", "NEGOTIATED"),
            Inv("INV-008", "S-001", 4_200.00m, "2026-05-29"),
            Inv("INV-009", "S-001", 12_000.00m, "2026-06-10"),
            Inv("INV-010", "S-002", 7_500.00m, "2026-04-20"),
            Inv("INV-011", "S-002", 30_000.00m, "2026-04-15"),
            Inv("INV-012", "S-001", 30_000.00m, "2026-04-15"),
            Inv("INV-013", "S-001", 1_500.00m, "2026-04-10", "BLOCKED"));
        await db.SaveChangesAsync(ct);
        logger.LogInformation("Semilla del Anexo A cargada.");
        return true;
    }

    private static bool IsValid(string? password) => !string.IsNullOrWhiteSpace(password) && password.Length >= 8;

    private async Task<bool> AddMissingUsersAsync(CancellationToken ct)
    {
        if (!IsValid(options.Value.Password) || !await db.Suppliers.AnyAsync(s => s.Id == "S-001", ct))
        {
            return false;
        }

        var existing = await db.Users.Select(u => u.Email).ToListAsync(ct);
        var missing = SeedUsers(hasher.Hash(options.Value.Password!)).Where(u => !existing.Contains(u.Email)).ToList();
        db.Users.AddRange(missing);
        await db.SaveChangesAsync(ct);
        return missing.Count > 0;
    }

    /// <summary>Anexo A sin cambio (un rol cada uno) y el usuario mixto de ADR-021: SUPPLIER (S-001) y OPERATOR.</summary>
    private static List<UserEntity> SeedUsers(string hash) =>
    [
        User("U-001", "proveedor1@demo.test", "Proveedor 1 Demo", hash, "S-001", Roles.Supplier),
        User("U-002", "proveedor2@demo.test", "Proveedor 2 Demo", hash, "S-002", Roles.Supplier),
        User("U-003", "operador@demo.test", "Operador Demo", hash, null, Roles.Operator),
        User("U-004", "mixto@demo.test", "Usuario mixto Demo", hash, "S-001", Roles.Supplier, Roles.Operator),
    ];

    private static UserEntity User(string id, string email, string name, string hash, string? supplierId, params string[] roles) => new()
    {
        Id = id, Email = email, DisplayName = name, PasswordHash = hash, SupplierId = supplierId,
        Roles = roles.Select(r => new UserRoleEntity { UserId = id, Role = r }).ToList(),
    };

    private static InvoiceEntity Inv(string id, string supplier, decimal amount, string due, string status = "AVAILABLE") => new()
    {
        Id = id,
        SupplierId = supplier,
        Amount = amount,
        DueDate = DateOnly.ParseExact(due, "yyyy-MM-dd", CultureInfo.InvariantCulture),
        Status = status,
    };
}
