using OrderPro.Modules.Engagement.Domain.Discounts.DiscountTiers;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace OrderPro.Modules.Engagement.Infrastructure.Discounts.Configurations;

internal sealed class DiscountTierGiftOptionItemConfiguration : IEntityTypeConfiguration<DiscountTierGiftOptionItem>
{
    public void Configure(EntityTypeBuilder<DiscountTierGiftOptionItem> builder)
    {
        builder.ToTable("DiscountTierGiftOptionItems");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Unit).HasMaxLength(20).IsRequired();
    }
}
