using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using ProntoPago.Infrastructure.Persistence.Entities;

namespace ProntoPago.Infrastructure.Persistence.Configurations;

public sealed class TreasuryPaymentConfiguration : IEntityTypeConfiguration<TreasuryPaymentEntity>
{
    public void Configure(EntityTypeBuilder<TreasuryPaymentEntity> b)
    {
        b.ToTable("treasury_payments").HasKey(x => x.Reference);
        b.Property(x => x.Amount).HasColumnName("amount_cents").HasConversion(AppDbContext.Cents);
    }
}