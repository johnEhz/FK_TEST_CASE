using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using ProntoPago.Infrastructure.Persistence.Entities;

namespace ProntoPago.Infrastructure.Persistence.Configurations;

public sealed class OutboxMessageConfiguration : IEntityTypeConfiguration<OutboxMessageEntity>
{
    public void Configure(EntityTypeBuilder<OutboxMessageEntity> b)
    {
        b.ToTable("outbox").HasKey(x => x.Id);
        b.Property(x => x.Id).ValueGeneratedOnAdd();
        b.HasIndex(x => x.MessageId).IsUnique();
        b.HasIndex(x => new { x.Status, x.AvailableAt }).HasDatabaseName("ix_outbox_pending");
        b.HasIndex(x => x.NegotiationId).HasDatabaseName("ix_outbox_negotiation");
        b.ToTable(t => t.HasCheckConstraint("ck_outbox_status", "status IN ('PENDING', 'DONE')"));
        b.HasOne<NegotiationEntity>().WithMany().HasForeignKey(x => x.NegotiationId).OnDelete(DeleteBehavior.Restrict);
    }
}