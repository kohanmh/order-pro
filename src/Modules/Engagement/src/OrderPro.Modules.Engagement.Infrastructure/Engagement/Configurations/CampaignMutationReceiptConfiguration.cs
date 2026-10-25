using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using OrderPro.Modules.Engagement.Domain.Campaigns;

namespace OrderPro.Modules.Engagement.Infrastructure.Engagement.Configurations;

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
