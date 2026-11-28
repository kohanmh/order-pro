using OrderPro.Modules.Pricing.Domain.PricingMutationReceipts;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace OrderPro.Modules.Pricing.Infrastructure.Receipts.Configurations;

internal sealed class PricingMutationReceiptConfiguration : IEntityTypeConfiguration<PricingMutationReceipt>
{
    public void Configure(EntityTypeBuilder<PricingMutationReceipt> builder)
    {
        builder.ToTable("MutationReceipts");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Key).HasMaxLength(160).IsRequired();
        builder.Property(x => x.Fingerprint).HasMaxLength(64).IsRequired();
        builder.Property(x => x.ResourceId).IsRequired();
    }
}
