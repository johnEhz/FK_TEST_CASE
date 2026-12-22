using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using ProntoPago.Infrastructure.Persistence.Entities;

namespace ProntoPago.Infrastructure.Persistence.Configurations;

public sealed class UserConfiguration : IEntityTypeConfiguration<UserEntity>
{
    public void Configure(EntityTypeBuilder<UserEntity> b)
    {
        b.ToTable("users", t =>
        {
            t.HasCheckConstraint("ck_users_role", "role IN ('SUPPLIER', 'OPERATOR')");
            t.HasCheckConstraint("ck_users_supplier", "(role = 'SUPPLIER' AND supplier_id IS NOT NULL) OR (role = 'OPERATOR' AND supplier_id IS NULL)");
        }).HasKey(x => x.Id);
        b.HasIndex(x => x.Email).IsUnique();
        b.HasOne<SupplierEntity>().WithMany().HasForeignKey(x => x.SupplierId).OnDelete(DeleteBehavior.Restrict);
    }
}