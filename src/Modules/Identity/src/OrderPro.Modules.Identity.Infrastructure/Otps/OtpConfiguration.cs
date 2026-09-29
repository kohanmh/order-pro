using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using OrderPro.Modules.Identity.Domain.Installations;
using OrderPro.Modules.Identity.Domain.Otps;

namespace OrderPro.Modules.Identity.Infrastructure.Otps;

internal sealed class OtpCodeConfiguration : IEntityTypeConfiguration<OtpCode>
{
    public void Configure(EntityTypeBuilder<OtpCode> builder)
    {
        builder.ToTable("OtpCodes");
        builder.HasKey(code => code.Id);
        builder.Property(code => code.Mobile).HasMaxLength(20).IsRequired();
        builder.Property(code => code.CodeHash).HasMaxLength(64).IsRequired();
        builder.HasIndex(code => new { code.Mobile, code.IsUsed }).HasDatabaseName("IX_OtpCodes_Mobile_Used");
    }
}

internal sealed class OtpSendConfiguration : IEntityTypeConfiguration<OtpSend>
{
    public void Configure(EntityTypeBuilder<OtpSend> builder)
    {
        builder.ToTable("OtpSends");
        builder.HasKey(send => send.Id);
        builder.Property(send => send.Mobile).HasMaxLength(20).IsRequired();
        builder.Property(send => send.IpAddress).HasMaxLength(45).IsRequired();
        builder.HasIndex(send => new { send.Mobile, send.CreatedAtUtc }).HasDatabaseName("IX_OtpSends_Mobile_Created");
        builder.HasIndex(send => new { send.IpAddress, send.CreatedAtUtc }).HasDatabaseName("IX_OtpSends_Ip_Created");
    }
}

internal sealed class OtpVerifyAttemptConfiguration : IEntityTypeConfiguration<OtpVerifyAttempt>
{
    public void Configure(EntityTypeBuilder<OtpVerifyAttempt> builder)
    {
        builder.ToTable("OtpVerifyAttempts");
        builder.HasKey(attempt => attempt.Id);
        builder.Property(attempt => attempt.IpAddress).HasMaxLength(45).IsRequired();
        builder.HasIndex(attempt => new { attempt.OtpCodeId, attempt.IpAddress }).HasDatabaseName("IX_OtpVerifyAttempts_Challenge");
    }
}

internal sealed class AppInstallationConfiguration : IEntityTypeConfiguration<AppInstallation>
{
    public void Configure(EntityTypeBuilder<AppInstallation> builder)
    {
        builder.ToTable("AppInstallations");
        builder.HasKey(installation => installation.Id);
        builder.Property(installation => installation.DeviceId).HasMaxLength(255).IsRequired();
        builder.Property(installation => installation.Platform).HasMaxLength(50).IsRequired();
        builder.Property(installation => installation.UserAgent).IsRequired();
        builder.HasIndex(installation => new { installation.UserId, installation.DeviceId })
            .IsUnique()
            .HasDatabaseName("IX_AppInstallations_User_Device");
    }
}
