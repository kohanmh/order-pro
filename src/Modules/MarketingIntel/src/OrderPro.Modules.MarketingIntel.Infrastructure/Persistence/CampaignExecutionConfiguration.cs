using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using OrderPro.Modules.MarketingIntel.Domain;

namespace OrderPro.Modules.MarketingIntel.Infrastructure.Persistence;

internal sealed class CampaignExecutionConfiguration : IEntityTypeConfiguration<CampaignExecution>
{
    public void Configure(EntityTypeBuilder<CampaignExecution> builder)
    {
        builder.ToTable("CampaignExecutions");
        builder.HasKey(item => item.Id);
        builder.Property(item => item.Status).HasConversion<string>().HasMaxLength(16);
        builder.Property(item => item.SkipReason).HasMaxLength(64).IsRequired();
        builder.Property(item => item.DecisionReason).HasMaxLength(255).IsRequired();
        builder.Property(item => item.Channel).HasConversion<string>().HasMaxLength(16);
        builder.HasIndex(item => new { item.CampaignId, item.UserId }).IsUnique();
    }
}
