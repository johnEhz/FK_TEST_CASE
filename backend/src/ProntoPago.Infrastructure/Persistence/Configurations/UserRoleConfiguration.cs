using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using ProntoPago.Infrastructure.Persistence.Entities;

namespace ProntoPago.Infrastructure.Persistence.Configurations;

public sealed class UserRoleConfiguration : IEntityTypeConfiguration<UserRoleEntity>
{
    public void Configure(EntityTypeBuilder<UserRoleEntity> b)
    {
        b.ToTable("user_roles", t => t.HasCheckConstraint("ck_user_roles_role", "role IN ('SUPPLIER', 'OPERATOR')"))
            .HasKey(x => new { x.UserId, x.Role });
        b.HasOne<UserEntity>().WithMany(u => u.Roles).HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Cascade);
    }
}