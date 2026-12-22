using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using ProntoPago.Infrastructure.Persistence.Entities;

namespace ProntoPago.Infrastructure.Persistence.Configurations;

public sealed class DevSettingConfiguration : IEntityTypeConfiguration<DevSettingEntity>
{
    public void Configure(EntityTypeBuilder<DevSettingEntity> b) => b.ToTable("dev_settings").HasKey(x => x.Key);
}