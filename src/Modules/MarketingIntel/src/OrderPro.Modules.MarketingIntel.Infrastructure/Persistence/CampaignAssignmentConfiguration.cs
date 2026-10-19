using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using OrderPro.Modules.MarketingIntel.Domain;

namespace OrderPro.Modules.MarketingIntel.Infrastructure.Persistence;

internal sealed class CampaignAssignmentConfiguration : IEntityTypeConfiguration<CampaignAssignment>
{
    public void Configure(EntityTypeBuilder<CampaignAssignment> builder)
    {
        builder.ToTable("CampaignAssignments");
        builder.HasKey(item => item.Id);
        builder.Property(item => item.Variant).HasConversion<string>().HasMaxLength(16);
        builder.Property(item => item.Content).HasConversion<string>().HasMaxLength(8);
        builder.Property(item => item.AssignmentKey).HasMaxLength(32).IsRequired();
        builder.HasIndex(item => new { item.CampaignId, item.UserId }).IsUnique();
        builder.HasIndex(item => item.AssignmentKey).IsUnique();
    }
}
