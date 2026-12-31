using OrderPro.Modules.Identity.Domain.Users;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace OrderPro.Modules.Identity.Infrastructure.Users.Configurations;

internal sealed class UserConfiguration : IEntityTypeConfiguration<User>
{
    public void Configure(EntityTypeBuilder<User> builder)
    {
        builder.ToTable("Users");
        builder.HasKey(u => u.Id);
        builder.Property(u => u.FirstName).IsRequired().HasMaxLength(150);
        builder.Property(u => u.LastName).IsRequired().HasMaxLength(150);
        builder.Property(u => u.Username).IsRequired(false).HasMaxLength(150);
        builder.Property(u => u.PasswordHash).IsRequired(false).HasMaxLength(250);
        builder.Property(u => u.Mobile).IsRequired().HasMaxLength(20);
        builder.Property(u => u.Email).IsRequired(false).HasMaxLength(250);
        builder.Property(u => u.Position).IsRequired(false).HasMaxLength(100);
        builder.Property(u => u.RowVersion).IsRowVersion();
        builder.Property(u => u.Status).IsRequired().HasConversion<int>();
        builder.Property(u => u.MaxActiveDevices).IsRequired();
        builder.Property(u => u.DeviceAccessIntervalHours).IsRequired();
        builder.Property(u => u.SecurityStamp).IsRequired();
        builder.Property(u => u.IdentityId).IsRequired(false).HasMaxLength(450);
        builder.Property(u => u.RegistrationProof).HasMaxLength(64);

        builder.HasIndex(u => u.IdentityId).IsUnique().HasFilter("[IdentityId] IS NOT NULL").HasDatabaseName("IX_Users_IdentityId");
        builder.HasIndex(u => u.Mobile).IsUnique().HasDatabaseName("IX_Users_Mobile");
        builder.HasIndex(u => u.Email).IsUnique().HasDatabaseName("IX_Users_Email");
        builder.HasIndex(u => u.Username).IsUnique().HasDatabaseName("IX_Users_Username");
    }
}
