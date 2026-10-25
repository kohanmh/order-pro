using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using OrderPro.Modules.Engagement.Domain.Campaigns;

namespace OrderPro.Modules.Engagement.Infrastructure.Engagement.Configurations;

internal sealed class PushCampaignRecipientConfiguration : IEntityTypeConfiguration<PushCampaignRecipient>
{
    public void Configure(EntityTypeBuilder<PushCampaignRecipient> builder)
    {
        builder.ToTable("PushCampaignRecipients");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.SubscriptionReference).HasMaxLength(200).IsRequired();
        builder.Property(x => x.LeaseOwner).HasMaxLength(100);
        builder.Property(x => x.Status).HasConversion<string>().HasMaxLength(20);
        builder.Property(x => x.RowVersion).IsRowVersion();
        builder.HasIndex(x => new { x.CampaignId, x.SubscriptionReference }).IsUnique();
        builder.HasIndex(x => new { x.CampaignId, x.Status, x.NextAttemptAtUtc });
        builder.HasIndex(x => new { x.Status, x.LeaseExpiresAtUtc });
    }
}
