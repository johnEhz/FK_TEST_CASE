using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using ProntoPago.Infrastructure.Persistence.Entities;

namespace ProntoPago.Infrastructure.Persistence.Configurations;

public sealed class InvoiceConfiguration : IEntityTypeConfiguration<InvoiceEntity>
{
    public void Configure(EntityTypeBuilder<InvoiceEntity> b)
    {
        b.ToTable("invoices", t =>
        {
            t.HasCheckConstraint("ck_invoices_amount", "amount_cents > 0");
            t.HasCheckConstraint("ck_invoices_status", "status IN ('AVAILABLE', 'RESERVED', 'NEGOTIATED', 'BLOCKED')");
        }).HasKey(x => x.Id);
        b.Property(x => x.Amount).HasColumnName("amount_cents").HasConversion(AppDbContext.Cents);
        b.HasIndex(x => x.SupplierId).HasDatabaseName("ix_invoices_supplier");
        b.HasOne<SupplierEntity>().WithMany().HasForeignKey(x => x.SupplierId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<NegotiationEntity>().WithMany().HasForeignKey(x => x.NegotiationId).OnDelete(DeleteBehavior.Restrict);
    }
}