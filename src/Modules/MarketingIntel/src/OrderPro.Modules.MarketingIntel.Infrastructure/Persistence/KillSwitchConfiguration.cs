using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using OrderPro.Modules.MarketingIntel.Domain;

namespace OrderPro.Modules.MarketingIntel.Infrastructure.Persistence;

internal sealed class KillSwitchConfiguration : IEntityTypeConfiguration<KillSwitch>
{
    public void Configure(EntityTypeBuilder<KillSwitch> builder)
    {
        builder.ToTable("KillSwitches");
        builder.HasKey(item => item.Id);
        builder.Property(item => item.Scope).HasConversion<string>().HasMaxLength(16);
        builder.HasIndex(item => item.Scope).IsUnique();
    }
}
