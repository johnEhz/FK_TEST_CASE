using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using ProntoPago.Infrastructure.Persistence.Entities;

namespace ProntoPago.Infrastructure.Persistence.Configurations;

public sealed class NegotiationConfiguration : IEntityTypeConfiguration<NegotiationEntity>
{
    public void Configure(EntityTypeBuilder<NegotiationEntity> b)
    {
        b.ToTable("negotiations", t =>
        {
            t.HasCheckConstraint("ck_negotiations_status", "status IN ('QUOTED','CONFIRMED','CANCELLED','EXPIRED','DISBURSING','DISBURSED','DISBURSEMENT_FAILED','CLOSED')");
            t.HasCheckConstraint("ck_negotiations_net", "total_net_cents > 0");
        }).HasKey(x => x.Id);
        b.Property(x => x.TotalAmount).HasColumnName("total_amount_cents").HasConversion(AppDbContext.Cents);
        b.Property(x => x.TotalDiscount).HasColumnName("total_discount_cents").HasConversion(AppDbContext.Cents);
        b.Property(x => x.TotalCommission).HasColumnName("total_commission_cents").HasConversion(AppDbContext.Cents);
        b.Property(x => x.TotalNet).HasColumnName("total_net_cents").HasConversion(AppDbContext.Cents);
        b.HasIndex(x => x.PaymentReference).IsUnique(); // RN-15: referencia única por negociación
        b.HasIndex(x => new { x.SupplierId, x.CreatedAt }).HasDatabaseName("ix_negotiations_supplier");
        b.HasOne<SupplierEntity>().WithMany().HasForeignKey(x => x.SupplierId).OnDelete(DeleteBehavior.Restrict);
    }
}