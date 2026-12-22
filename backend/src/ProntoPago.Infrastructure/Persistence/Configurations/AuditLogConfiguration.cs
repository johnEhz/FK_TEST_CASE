using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using ProntoPago.Infrastructure.Persistence.Entities;

namespace ProntoPago.Infrastructure.Persistence.Configurations;

public sealed class AuditLogConfiguration : IEntityTypeConfiguration<AuditLogEntity>
{
    public void Configure(EntityTypeBuilder<AuditLogEntity> b)
    {
        b.ToTable("audit_log", t => t.HasCheckConstraint("ck_audit_log_kind",
            "kind IN ('STATE_CHANGE','CREDIT_MOVEMENT','PAYMENT_ATTEMPT','TREASURY_QUERY','AMBIGUITY_DETECTED','AMBIGUITY_RESOLVED','RESUMED_AFTER_RESTART','CREDIT_LIMIT_ASSIGNED')"))
            .HasKey(x => x.Id);
        b.Property(x => x.Id).ValueGeneratedOnAdd();
        b.Property(x => x.Amount).HasColumnName("amount_cents").HasConversion(AppDbContext.Cents);
        b.HasIndex(x => new { x.NegotiationId, x.Id }).HasDatabaseName("ix_audit_negotiation");
    }
}