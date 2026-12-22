using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using ProntoPago.Infrastructure.Persistence.Entities;

namespace ProntoPago.Infrastructure.Persistence.Configurations;

public sealed class NegotiationItemConfiguration : IEntityTypeConfiguration<NegotiationItemEntity>
{
    public void Configure(EntityTypeBuilder<NegotiationItemEntity> b)
    {
        b.ToTable("negotiation_items", t => t.HasCheckConstraint("ck_negotiation_items_net", "net_cents > 0"))
            .HasKey(x => new { x.NegotiationId, x.InvoiceId });
        b.Property(x => x.Amount).HasColumnName("amount_cents").HasConversion(AppDbContext.Cents);
        b.Property(x => x.Discount).HasColumnName("discount_cents").HasConversion(AppDbContext.Cents);
        b.Property(x => x.Commission).HasColumnName("commission_cents").HasConversion(AppDbContext.Cents);
        b.Property(x => x.Net).HasColumnName("net_cents").HasConversion(AppDbContext.Cents);
        // RN-08: una factura solo puede estar en una negociación activa. Segunda barrera tras la reserva condicional.
        b.HasIndex(x => x.InvoiceId).IsUnique().HasFilter("is_active").HasDatabaseName("ux_negotiation_items_active_invoice");
        b.HasOne<NegotiationEntity>().WithMany().HasForeignKey(x => x.NegotiationId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<InvoiceEntity>().WithMany().HasForeignKey(x => x.InvoiceId).OnDelete(DeleteBehavior.Restrict);
    }
}