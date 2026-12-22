using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using ProntoPago.Infrastructure.Persistence.Entities;

namespace ProntoPago.Infrastructure.Persistence.Configurations;

public sealed class SupplierConfiguration : IEntityTypeConfiguration<SupplierEntity>
{
    public void Configure(EntityTypeBuilder<SupplierEntity> b)
    {
        b.ToTable("suppliers", t =>
        {
            t.HasCheckConstraint("ck_suppliers_nonnegative", "reserved_cents >= 0 AND used_cents >= 0");
            t.HasCheckConstraint("ck_suppliers_limit", "limit_cents IS NULL OR reserved_cents + used_cents <= limit_cents");
        }).HasKey(x => x.Id);
        b.HasOne<PayerEntity>().WithMany().HasForeignKey(x => x.PayerId).OnDelete(DeleteBehavior.Restrict);
    }
}