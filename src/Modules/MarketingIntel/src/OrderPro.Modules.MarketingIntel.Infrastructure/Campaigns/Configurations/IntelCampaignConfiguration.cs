using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using OrderPro.Modules.MarketingIntel.Domain;

namespace OrderPro.Modules.MarketingIntel.Infrastructure.Persistence;

internal sealed class IntelCampaignConfiguration : IEntityTypeConfiguration<IntelCampaign>
{
    public void Configure(EntityTypeBuilder<IntelCampaign> builder)
    {
        builder.ToTable("Campaigns");
        builder.HasKey(item => item.Id);
        builder.Property(item => item.Title).HasMaxLength(200).IsRequired();
        builder.Property(item => item.Objective).HasMaxLength(255).IsRequired();
        builder.Property(item => item.Channel).HasConversion<string>().HasMaxLength(16);
        builder.Property(item => item.Status).HasConversion<string>().HasMaxLength(32);
        builder.Property(item => item.ControlRate).HasPrecision(9, 4);
        builder.Property(item => item.VariantBRate).HasPrecision(9, 4);
        builder.Property(item => item.MessageTitle).HasMaxLength(200).IsRequired();
        builder.Property(item => item.MessageBody).HasMaxLength(4000).IsRequired();
        builder.Property(item => item.VariantBTitle).HasMaxLength(200).IsRequired();
        builder.Property(item => item.VariantBBody).HasMaxLength(4000).IsRequired();
        builder.Property(item => item.LandingUrl).HasMaxLength(500).IsRequired();
        builder.Property(item => item.BudgetLimit).HasPrecision(18, 4);
        builder.Property(item => item.BudgetSpent).HasPrecision(18, 4);
        builder.Property(item => item.CostPerMessage).HasPrecision(18, 4);
        builder.Property(item => item.MinChurnScore).HasPrecision(18, 4);
        builder.Property(item => item.MinPropensityScore).HasPrecision(18, 4);
        builder.Property(item => item.Hypothesis).HasMaxLength(500).IsRequired();
        builder.Property(item => item.KpiName).HasMaxLength(80).IsRequired();
        builder.Property(item => item.ScenarioType).HasMaxLength(64).IsRequired();
    }
}
