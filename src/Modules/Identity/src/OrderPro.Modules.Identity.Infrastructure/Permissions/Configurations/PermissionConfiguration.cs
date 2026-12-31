using OrderPro.Modules.Identity.Domain.Permissions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace OrderPro.Modules.Identity.Infrastructure.Permissions.Configurations;

internal sealed class PermissionConfiguration : IEntityTypeConfiguration<Permission>
{
    public void Configure(EntityTypeBuilder<Permission> builder)
    {
        builder.ToTable("Permissions");
        builder.HasKey(p => p.Id);
        builder.Property(p => p.Name).IsRequired().HasMaxLength(250);
        builder.Property(p => p.DisplayNameFa).IsRequired().HasMaxLength(250);
        builder.Property(p => p.Module).IsRequired().HasMaxLength(200);
        builder.Property(p => p.ModuleFa).IsRequired().HasMaxLength(200);
        builder.Property(p => p.Resource).IsRequired().HasMaxLength(200);
        builder.Property(p => p.ResourceFa).IsRequired().HasMaxLength(200);
        builder.Property(p => p.Application).IsRequired().HasConversion<int>();

        builder.HasData(PermissionSeedData.All);
    }
}