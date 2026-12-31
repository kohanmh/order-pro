using OrderPro.Modules.Identity.Domain.Devices.DeviceAccessControls;
using OrderPro.Modules.Identity.Domain.Users.ValueObjects;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace OrderPro.Modules.Identity.Infrastructure.Devices;

internal sealed class DeviceAccessControlConfiguration : IEntityTypeConfiguration<DeviceAccessControl>
{
    public void Configure(EntityTypeBuilder<DeviceAccessControl> builder)
    {
        builder.ToTable("DeviceAccessControls");
        builder.HasKey(control => control.Id);
        builder.Property(control => control.Id).HasColumnName("UserId");
        builder.Ignore(control => control.UserId);
        builder.Property(control => control.UpdatedAt).IsRequired();

        builder.HasIndex(control => new { control.AllowedDeviceId, control.Id })
            .HasDatabaseName("IX_DeviceAccessControls_AllowedDevice_User");
    }
}
