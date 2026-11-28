using OrderPro.Modules.Engagement.Domain.PushCampaigns.CampaignMutationReceipts;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace OrderPro.Modules.Engagement.Infrastructure.Campaigns.Configurations;

internal sealed class CampaignMutationReceiptConfiguration : IEntityTypeConfiguration<CampaignMutationReceipt>
{
    public void Configure(EntityTypeBuilder<CampaignMutationReceipt> builder)
    {
        builder.ToTable("CampaignMutationReceipts");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.IdempotencyKey).HasMaxLength(160).IsRequired();
        builder.Property(x => x.RequestFingerprint).HasMaxLength(64).IsRequired();
        builder.Property(x => x.Operation).HasMaxLength(40).IsRequired();
    }
}
