using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using OrderPro.Modules.Engagement.Domain.Campaigns;

namespace OrderPro.Modules.Engagement.Infrastructure.Engagement.Configurations;

internal sealed class PushCampaignConfiguration : IEntityTypeConfiguration<PushCampaign>
{
    public void Configure(EntityTypeBuilder<PushCampaign> builder)
    {
        builder.ToTable("PushCampaigns");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Title).HasMaxLength(120).IsRequired();
        builder.Property(x => x.Body).HasMaxLength(1000).IsRequired();
        builder.Property(x => x.TargetPath).HasMaxLength(500).IsRequired();
        builder.Property(x => x.MediaObjectKey).HasMaxLength(500);
        builder.Property(x => x.PosterObjectKey).HasMaxLength(500);
        builder.Property(x => x.LastError).HasMaxLength(2000).IsRequired();
        builder.Property(x => x.MediaKind).HasConversion<string>().HasMaxLength(20);
        builder.Property(x => x.AudienceSpecification).HasMaxLength(4000).IsRequired();
        builder.Property(x => x.AudienceKind).HasConversion<string>().HasMaxLength(32);
        builder.Property(x => x.Status).HasConversion<string>().HasMaxLength(32);
        builder.Property(x => x.RowVersion).IsRowVersion();
        builder.HasIndex(x => new { x.Status, x.CreatedAtUtc });
        builder.Navigation(x => x.Recipients).HasField("_recipients");
        builder.HasMany(x => x.Recipients)
            .WithOne(x => x.Campaign)
            .HasForeignKey(x => x.CampaignId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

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

internal sealed class CampaignMutationReceiptConfiguration : IEntityTypeConfiguration<CampaignMutationReceipt>
{
    public void Configure(EntityTypeBuilder<CampaignMutationReceipt> builder)
    {
        builder.ToTable("CampaignMutationReceipts");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.IdempotencyKey).HasMaxLength(160).IsRequired();
        builder.Property(x => x.RequestFingerprint).HasMaxLength(64).IsRequired();
        builder.Property(x => x.Operation).HasMaxLength(40).IsRequired();
        builder.HasIndex(x => x.IdempotencyKey).IsUnique();
    }
}
