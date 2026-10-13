using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using OrderPro.Modules.Identity.Domain.Settings;

namespace OrderPro.Modules.Identity.Infrastructure.Settings.Configurations;

internal sealed class RuntimeSettingAuditConfiguration : IEntityTypeConfiguration<RuntimeSettingAudit>
{
    public void Configure(EntityTypeBuilder<RuntimeSettingAudit> builder)
    {
        builder.ToTable("RuntimeSettingAudits");
        builder.HasKey(item => item.Id);
        builder.Property(item => item.Key).HasMaxLength(150).IsRequired();
        builder.Property(item => item.PreviousValue).HasMaxLength(4000);
        builder.Property(item => item.NewValue).HasMaxLength(4000);
        builder.Property(item => item.Action).HasMaxLength(20).IsRequired();
        builder.HasIndex(item => item.Key);
        builder.HasIndex(item => item.OccurredAtUtc);
    }
}
