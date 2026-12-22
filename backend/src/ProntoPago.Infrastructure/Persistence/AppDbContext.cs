using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
using ProntoPago.Infrastructure.Persistence.Entities;

namespace ProntoPago.Infrastructure.Persistence;

public sealed class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    public DbSet<PayerRow> Payers => Set<PayerRow>();
    public DbSet<SupplierRow> Suppliers => Set<SupplierRow>();
    public DbSet<UserRow> Users => Set<UserRow>();
    public DbSet<InvoiceRow> Invoices => Set<InvoiceRow>();
    public DbSet<IdempotencyKeyRow> IdempotencyKeys => Set<IdempotencyKeyRow>();
    public DbSet<NegotiationRow> Negotiations => Set<NegotiationRow>();
    public DbSet<NegotiationItemRow> NegotiationItems => Set<NegotiationItemRow>();
    public DbSet<AuditLogRow> AuditLog => Set<AuditLogRow>();
    public DbSet<OutboxMessageEntity> Outbox => Set<OutboxMessageEntity>();
    public DbSet<TreasuryPaymentEntity> TreasuryPayments => Set<TreasuryPaymentEntity>();
    public DbSet<TreasuryAttemptEntity> TreasuryAttempts => Set<TreasuryAttemptEntity>();
    public DbSet<DevSettingEntity> DevSettings => Set<DevSettingEntity>();

    // decimal con 2 decimales <-> centavos enteros, exacto (ADR-001, ADR-003).
    internal static readonly ValueConverter<decimal, long> Cents = new(
        v => decimal.ToInt64(v * 100m),
        v => v / 100m);

    private static readonly ValueConverter<DateOnly, string> IsoDate = new(
        v => v.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
        v => DateOnly.ParseExact(v, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None));

    protected override void OnModelCreating(ModelBuilder b)
    {
        b.Entity<PayerRow>(e =>
        {
            e.ToTable("payers").HasKey(x => x.Id);
            e.Property(x => x.Limit).HasColumnName("limit_cents").HasConversion(Cents);
            e.Property(x => x.Reserved).HasColumnName("reserved_cents").HasConversion(Cents);
            e.Property(x => x.Used).HasColumnName("used_cents").HasConversion(Cents);
        });
        b.Entity<SupplierRow>(e =>
        {
            e.ToTable("suppliers").HasKey(x => x.Id);
            e.Property(x => x.Limit).HasColumnName("limit_cents").HasConversion(Cents);
            e.Property(x => x.Reserved).HasColumnName("reserved_cents").HasConversion(Cents);
            e.Property(x => x.Used).HasColumnName("used_cents").HasConversion(Cents);
        });
        b.Entity<UserRow>().ToTable("users").HasKey(x => x.Id);
        b.Entity<InvoiceRow>(e =>
        {
            e.ToTable("invoices").HasKey(x => x.Id);
            e.Property(x => x.Amount).HasColumnName("amount_cents").HasConversion(Cents);
            e.Property(x => x.DueDate).HasConversion(IsoDate);
        });
        b.Entity<NegotiationRow>(e =>
        {
            e.ToTable("negotiations").HasKey(x => x.Id);
            e.Property(x => x.ValueDate).HasConversion(IsoDate);
            e.Property(x => x.TotalAmount).HasColumnName("total_amount_cents").HasConversion(Cents);
            e.Property(x => x.TotalDiscount).HasColumnName("total_discount_cents").HasConversion(Cents);
            e.Property(x => x.TotalCommission).HasColumnName("total_commission_cents").HasConversion(Cents);
            e.Property(x => x.TotalNet).HasColumnName("total_net_cents").HasConversion(Cents);
        });
        b.Entity<NegotiationItemRow>(e =>
        {
            e.ToTable("negotiation_items").HasKey(x => new { x.NegotiationId, x.InvoiceId });
            e.Property(x => x.Amount).HasColumnName("amount_cents").HasConversion(Cents);
            e.Property(x => x.Discount).HasColumnName("discount_cents").HasConversion(Cents);
            e.Property(x => x.Commission).HasColumnName("commission_cents").HasConversion(Cents);
            e.Property(x => x.Net).HasColumnName("net_cents").HasConversion(Cents);
        });
        b.Entity<AuditLogRow>(e =>
        {
            e.ToTable("audit_log").HasKey(x => x.Id);
            e.Property(x => x.Amount).HasColumnName("amount_cents").HasConversion(Cents);
        });
        b.Entity<IdempotencyKeyRow>(e =>
        {
            e.ToTable("idempotency_keys").HasKey(x => new { x.CallerId, x.Key });
        });

        b.ApplyConfigurationsFromAssembly(typeof(AppDbContext).Assembly);

        // Columnas en snake_case salvo las ya fijadas arriba.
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



