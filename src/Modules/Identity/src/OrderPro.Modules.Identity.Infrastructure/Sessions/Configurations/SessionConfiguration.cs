using OrderPro.Modules.Identity.Domain;
using OrderPro.Modules.Identity.Domain.Sessions;
using OrderPro.Modules.Identity.Domain.Users.ValueObjects;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace OrderPro.Modules.Identity.Infrastructure.Sessions;

internal sealed class SessionConfiguration : IEntityTypeConfiguration<Session>
{
    public void Configure(EntityTypeBuilder<Session> builder)
    {
        builder.ToTable("Sessions");
        builder.HasKey(session => session.Id);
        builder.Property(session => session.UserId).IsRequired();
        builder.Property(session => session.ClientType).HasConversion<string>().HasMaxLength(20).IsRequired();
        builder.Property(session => session.AppClient).HasConversion<string>().HasMaxLength(20).IsRequired();
        builder.Property(session => session.CustomerId);
        builder.Property(session => session.StoreId);
        builder.Property(session => session.Status).HasConversion<string>().HasMaxLength(40).IsRequired();
        builder.Property(session => session.CreatedAt).IsRequired();
        builder.Property(session => session.ExpiresAt).IsRequired();
        builder.Property(session => session.RevocationReason).HasConversion<string>().HasMaxLength(40);
        builder.Property(session => session.RefreshTokenHash).HasMaxLength(128).IsRequired();
        builder.Property(session => session.RefreshTokenExpiresAt).IsRequired();
        builder.Property(session => session.RefreshTokenCreatedAt).IsRequired();
        builder.Property(session => session.ExternalSessionId).HasMaxLength(64);
        builder.Property(session => session.IpAddress).HasMaxLength(45);
        builder.Property(session => session.UserAgent).HasColumnType("nvarchar(max)");

        builder.HasIndex(session => session.RefreshTokenHash)
            .IsUnique()
            .HasDatabaseName("IX_Sessions_RefreshTokenHash");
        builder.HasIndex(session => new { session.UserId, session.ExpiresAt })
            .HasDatabaseName("IX_Sessions_User_Expires");
        builder.HasIndex(session => new { session.DeviceId, session.ExpiresAt })
            .HasDatabaseName("IX_Sessions_Device_Expires");
        builder.HasIndex(session => new { session.UserId, session.Status })
            .HasDatabaseName("IX_Sessions_User_Status");
        builder.HasIndex(session => session.ExternalSessionId)
            .HasDatabaseName("IX_Sessions_ExternalSessionId");
        builder.HasIndex(session => new { session.UserId, session.AppClient, session.Status })
            .HasDatabaseName("IX_Sessions_User_AppClient_Status");
    }
}
