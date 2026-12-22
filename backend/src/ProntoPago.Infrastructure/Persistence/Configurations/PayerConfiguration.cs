using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using ProntoPago.Infrastructure.Persistence.Entities;

namespace ProntoPago.Infrastructure.Persistence.Configurations;

public sealed class PayerConfiguration : IEntityTypeConfiguration<PayerEntity>
{
    public void Configure(EntityTypeBuilder<PayerEntity> b)
    {
        b.ToTable("payers", t => t.HasCheckConstraint("ck_payers_balance", "reserved_cents >= 0 AND used_cents >= 0 AND reserved_cents + used_cents <= limit_cents")).HasKey(x => x.Id);
        b.Property(x => x.Id).HasMaxLength(20);
    }
}