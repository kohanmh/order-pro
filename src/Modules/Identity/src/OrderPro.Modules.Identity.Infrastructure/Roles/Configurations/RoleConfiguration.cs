using OrderPro.Modules.Identity.Domain.Permissions;
using OrderPro.Modules.Identity.Domain.Roles;
using OrderPro.Modules.Identity.Domain.Users;
using OrderPro.Modules.Identity.Domain.Users.ValueObjects;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace OrderPro.Modules.Identity.Infrastructure.Roles.Configurations;

internal sealed class RoleConfiguration : IEntityTypeConfiguration<Role>
{
    public void Configure(EntityTypeBuilder<Role> builder)
    {
        builder.ToTable("Roles");
        builder.HasKey(role => role.Id);
        builder.Property(role => role.Name).IsRequired().HasMaxLength(250);
        builder.Property(role => role.Application).IsRequired().HasConversion<int>();
        // Role <> Permission
        builder.HasMany(role => role.Permissions)
                    .WithMany()
                    .UsingEntity("RolePermissions",
                        r => r.HasOne(typeof(Permission)).WithMany().HasForeignKey("PermissionId").HasPrincipalKey(nameof(Permission.Id)),
                        l => l.HasOne(typeof(Role)).WithMany().HasForeignKey("RoleId").HasPrincipalKey(nameof(Role.Id)),
                        j =>
                        {
                            j.HasKey("RoleId", "PermissionId");
                            j.HasData(RolePermissionSeedData.All);
                        });
        // Role <> User
        builder.HasMany(role => role.Users)
                    .WithMany(user => user.Roles)
            .UsingEntity(
                "UserRoles",
                r => r.HasOne(typeof(User)).WithMany().HasForeignKey("UserId").HasPrincipalKey(nameof(User.Id)),
                l => l.HasOne(typeof(Role)).WithMany().HasForeignKey("RoleId").HasPrincipalKey(nameof(Role.Id)),
                j => j.ToTable("UserRoles").HasKey("UserId", "RoleId"));

        builder.HasData(RoleSeedData.All);
    }
}