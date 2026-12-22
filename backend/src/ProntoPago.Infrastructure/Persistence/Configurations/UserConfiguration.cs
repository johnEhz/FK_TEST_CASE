using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using ProntoPago.Infrastructure.Persistence.Entities;

namespace ProntoPago.Infrastructure.Persistence.Configurations;

public sealed class UserConfiguration : IEntityTypeConfiguration<UserEntity>
{
    public void Configure(EntityTypeBuilder<UserEntity> b)
    {
        // shortcut: "con rol SUPPLIER, supplier_id no es nulo" cruza dos tablas y no cabe en un CHECK; lo garantizan la semilla
        // y AuthService (sin proveedor no se emite supplier_id). Un disparador lo haria cumplir en la base si se agregan altas de usuarios.
        b.ToTable("users").HasKey(x => x.Id);
        b.HasIndex(x => x.Email).IsUnique();
        b.HasOne<SupplierEntity>().WithMany().HasForeignKey(x => x.SupplierId).OnDelete(DeleteBehavior.Restrict);
    }
}