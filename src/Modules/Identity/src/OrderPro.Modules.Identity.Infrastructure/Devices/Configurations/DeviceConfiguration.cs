using OrderPro.Modules.Identity.Domain;
using OrderPro.Modules.Identity.Domain.Devices;
using OrderPro.Modules.Identity.Domain.Users.ValueObjects;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace OrderPro.Modules.Identity.Infrastructure.Devices;

internal sealed class DeviceConfiguration : IEntityTypeConfiguration<Device>
{
    public void Configure(EntityTypeBuilder<Device> builder)
    {
        builder.ToTable("Devices");
        builder.HasKey(device => device.Id);
        builder.Property(device => device.UserId).IsRequired();
        builder.Property(device => device.InstallationId).IsRequired();
        builder.Property(device => device.AppClient).HasConversion<string>().HasMaxLength(20).IsRequired();
        builder.Property(device => device.Platform).HasConversion<string>().HasMaxLength(20).IsRequired();
        builder.Property(device => device.DeviceName).HasMaxLength(150);
        builder.Property(device => device.DeviceModel).HasMaxLength(150);
        builder.Property(device => device.OsVersion).HasMaxLength(50);
        builder.Property(device => device.AppVersion).HasMaxLength(50);
        builder.Property(device => device.IsActive).IsRequired();
        builder.Property(device => device.RegisteredAt).IsRequired();
        builder.Property(device => device.CreatedAt).IsRequired();
        builder.Property(device => device.UpdatedAt).IsRequired();

        builder.HasIndex(device => new { device.UserId, device.InstallationId, device.AppClient })
            .IsUnique()
            .HasDatabaseName("IX_Devices_User_Installation_AppClient");
        builder.HasIndex(device => new { device.Id, device.UserId })
            .IsUnique()
            .HasDatabaseName("IX_Devices_Id_User");
        builder.HasIndex(device => new { device.UserId, device.AppClient, device.LastSeenAt })
            .HasDatabaseName("IX_Devices_User_AppClient_LastSeen");
    }
}
