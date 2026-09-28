using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using OrderPro.Modules.Identity.Domain.Devices;

namespace OrderPro.Modules.Identity.Infrastructure.Devices;

internal sealed class DeviceConfiguration : IEntityTypeConfiguration<Device>
{
    public void Configure(EntityTypeBuilder<Device> builder)
    {
        builder.ToTable("Devices");
        builder.HasKey(device => device.Id);
        builder.Property(device => device.UserId).IsRequired();
        builder.Property(device => device.DeviceId).IsRequired().HasMaxLength(255);
        builder.Property(device => device.DeviceName).IsRequired().HasMaxLength(255);
        builder.Property(device => device.IpAddress).HasMaxLength(45);
        builder.Property(device => device.UserAgent).IsRequired();
        builder.Property(device => device.IsActive).IsRequired();
        builder.Property(device => device.IsApproved).IsRequired();

        builder.HasIndex(device => new { device.UserId, device.DeviceId })
            .IsUnique()
            .HasDatabaseName("IX_Devices_User_Device");
        builder.HasIndex(device => new { device.UserId, device.IsActive, device.IsApproved })
            .HasDatabaseName("IX_Devices_User_State");
    }
}
