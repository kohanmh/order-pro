using OrderPro.Modules.Engagement.Domain.Discounts;
using OrderPro.Modules.Engagement.Domain.Discounts.DiscountTiers;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace OrderPro.Modules.Engagement.Infrastructure.Discounts.Configurations;

internal sealed class DiscountTierConfiguration : IEntityTypeConfiguration<DiscountTier>
{
    public void Configure(EntityTypeBuilder<DiscountTier> builder)
    {
        builder.ToTable("DiscountTiers");
        builder.HasKey(x => x.Id);
        builder.HasIndex(x => x.DiscountId);
        builder.HasIndex(x => new { x.DiscountId, x.TierOrder }).IsUnique();
        builder.Ignore(x => x.Value);
        builder.Ignore(x => x.ProductIds);
        builder.Ignore(x => x.HasQuantityCondition);
        builder.Ignore(x => x.HasCartonCondition);
        builder.Ignore(x => x.HasAmountCondition);
        builder.Ignore(x => x.HasDistinctProductBounds);
        builder.Ignore(x => x.HasTierLevelCondition);
        builder.Property(x => x.TierOrder).IsRequired();
        builder.Property(x => x.MinQuantity);
        builder.Property(x => x.MaxQuantity);
        builder.Property(x => x.MinCartons).HasPrecision(18, 6);
        builder.Property(x => x.MaxCartons).HasPrecision(18, 6);
        builder.Property(x => x.MinAmount);
        builder.Property(x => x.MaxAmount);
        builder.Property(x => x.MinDistinctProducts);
        builder.Property(x => x.MaxDistinctProducts);
        builder.Property(x => x.RewardKind).HasConversion<string>().HasMaxLength(20);
        builder.Property(x => x.Percent).HasColumnName("PercentValue").HasPrecision(9, 4);
        builder.Property(x => x.FixedAmount).HasPrecision(18, 2);
        builder.Property(x => x.RewardScope).HasConversion<byte>().IsRequired();
        builder.HasMany(x => x.GiftOptions)
            .WithOne(x => x.Tier)
            .HasForeignKey(x => x.TierId)
            .OnDelete(DeleteBehavior.Cascade);
        builder.Navigation(x => x.GiftOptions).HasField("_giftOptions");
        builder.HasMany(x => x.Products)
            .WithOne(x => x.Tier)
            .HasForeignKey(x => x.DiscountTierId)
            .OnDelete(DeleteBehavior.Cascade);
        builder.Navigation(x => x.Products).HasField("_products");
    }
}
