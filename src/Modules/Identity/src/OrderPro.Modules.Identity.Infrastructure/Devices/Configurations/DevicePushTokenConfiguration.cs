using OrderPro.Modules.Identity.Domain.Devices.DevicePushTokens;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace OrderPro.Modules.Identity.Infrastructure.Devices;

internal sealed class DevicePushTokenConfiguration : IEntityTypeConfiguration<DevicePushToken>
{
    public void Configure(EntityTypeBuilder<DevicePushToken> builder)
    {
        builder.ToTable("DevicePushTokens");
        builder.HasKey(token => token.Id);
        builder.Property(token => token.DeviceId).IsRequired();
        builder.Property(token => token.Provider).HasConversion<string>().HasMaxLength(20).IsRequired();
        builder.Property(token => token.TokenHash).HasMaxLength(128).IsRequired();
        builder.Property(token => token.TokenCiphertext).IsRequired();
        builder.Property(token => token.IsActive).IsRequired();
        builder.Property(token => token.RegisteredAt).IsRequired();

        builder.HasIndex(token => new { token.DeviceId, token.Provider })
            .IsUnique()
            .HasDatabaseName("IX_DevicePushTokens_Device_Provider");
        builder.HasIndex(token => new { token.Provider, token.TokenHash })
            .IsUnique()
            .HasDatabaseName("IX_DevicePushTokens_Provider_Hash");
    }
}
