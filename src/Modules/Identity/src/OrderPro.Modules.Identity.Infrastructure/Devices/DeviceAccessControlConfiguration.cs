using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using OrderPro.Modules.Identity.Domain.Devices;

namespace OrderPro.Modules.Identity.Infrastructure.Devices;

internal sealed class DeviceAccessControlConfiguration : IEntityTypeConfiguration<DeviceAccessControl>
{
    public void Configure(EntityTypeBuilder<DeviceAccessControl> builder)
    {
        builder.ToTable("DeviceAccessControls");
        builder.HasKey(control => control.UserId);
        builder.Property(control => control.UpdatedAt).IsRequired();

        builder.HasIndex(control => new { control.AllowedDeviceId, control.UserId })
            .HasDatabaseName("IX_DeviceAccessControls_AllowedDevice_User");
    }
}
