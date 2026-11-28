using OrderPro.Modules.Identity.Domain.RuntimeSettings;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace OrderPro.Modules.Identity.Infrastructure.Settings.Configurations;

internal sealed class RuntimeSettingConfiguration : IEntityTypeConfiguration<RuntimeSetting>
{
    public void Configure(EntityTypeBuilder<RuntimeSetting> builder)
    {
        builder.ToTable("RuntimeSettings");
        builder.HasKey(item => item.Id);
        builder.Property(item => item.Title).HasMaxLength(200).IsRequired();
        builder.Property(item => item.Key).HasMaxLength(150).IsRequired();
        builder.Property(item => item.Value).HasMaxLength(4000).IsRequired();
        builder.HasIndex(item => item.Key).IsUnique();
        builder.HasData(DataSeed());
    }

    private static object[] DataSeed() => RuntimeSettingSeedData.All;
}
