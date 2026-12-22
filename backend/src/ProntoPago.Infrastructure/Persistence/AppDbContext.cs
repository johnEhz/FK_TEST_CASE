using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
using ProntoPago.Infrastructure.Persistence.Entities;

namespace ProntoPago.Infrastructure.Persistence;

public sealed class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    public DbSet<PayerEntity> Payers => Set<PayerEntity>();
    public DbSet<SupplierEntity> Suppliers => Set<SupplierEntity>();
    public DbSet<UserEntity> Users => Set<UserEntity>();
    public DbSet<UserRoleEntity> UserRoles => Set<UserRoleEntity>();
    public DbSet<InvoiceEntity> Invoices => Set<InvoiceEntity>();
    public DbSet<IdempotencyKeyEntity> IdempotencyKeys => Set<IdempotencyKeyEntity>();
    public DbSet<NegotiationEntity> Negotiations => Set<NegotiationEntity>();
    public DbSet<NegotiationItemEntity> NegotiationItems => Set<NegotiationItemEntity>();
    public DbSet<AuditLogEntity> AuditLog => Set<AuditLogEntity>();
    public DbSet<OutboxMessageEntity> Outbox => Set<OutboxMessageEntity>();
    public DbSet<TreasuryPaymentEntity> TreasuryPayments => Set<TreasuryPaymentEntity>();
    public DbSet<TreasuryAttemptEntity> TreasuryAttempts => Set<TreasuryAttemptEntity>();
    public DbSet<DevSettingEntity> DevSettings => Set<DevSettingEntity>();

    // decimal con 2 decimales <-> centavos enteros (bigint), exacto (ADR-003, ADR-019). Suma, resta y comparación se trasladan
    // bien a SQL porque EF aplica el conversor al operando decimal.
    internal static readonly ValueConverter<decimal, long> Cents = new(
        v => decimal.ToInt64(v * 100m),
        v => v / 100m);

    protected override void OnModelCreating(ModelBuilder b)
    {
        b.ApplyConfigurationsFromAssembly(typeof(AppDbContext).Assembly);

        // Convención: columnas en snake_case salvo las ya fijadas en las configuraciones.
        foreach (var entity in b.Model.GetEntityTypes())
        {
            foreach (var property in entity.GetProperties())
            {
                if (property.GetColumnName() == property.Name)
                {
                    property.SetColumnName(ToSnake(property.Name));
                }
            }
        }
    }

    private static string ToSnake(string name) =>
        string.Concat(name.Select((c, i) => i > 0 && char.IsUpper(c) ? "_" + char.ToLowerInvariant(c) : char.ToLowerInvariant(c).ToString()));
}