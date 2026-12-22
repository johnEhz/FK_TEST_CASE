using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using ProntoPago.Infrastructure.Persistence.Entities;

namespace ProntoPago.Infrastructure.Persistence.Configurations;

public sealed class IdempotencyKeyConfiguration : IEntityTypeConfiguration<IdempotencyKeyEntity>
{
    public void Configure(EntityTypeBuilder<IdempotencyKeyEntity> b)
    {
        b.ToTable("idempotency_keys", t => t.HasCheckConstraint("ck_idempotency_status", "status IN ('IN_PROGRESS', 'COMPLETED')"))
            .HasKey(x => new { x.CallerId, x.Key }); // RN-18: la unicidad decide quién gana
        b.HasIndex(x => x.ExpiresAt).HasDatabaseName("ix_idempotency_expires");
    }
}