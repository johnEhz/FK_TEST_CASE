using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using ProntoPago.Infrastructure.Persistence.Entities;

namespace ProntoPago.Infrastructure.Persistence.Configurations;

public sealed class TreasuryAttemptConfiguration : IEntityTypeConfiguration<TreasuryAttemptEntity>
{
    public void Configure(EntityTypeBuilder<TreasuryAttemptEntity> b) => b.ToTable("treasury_attempts").HasKey(x => x.Reference);
}