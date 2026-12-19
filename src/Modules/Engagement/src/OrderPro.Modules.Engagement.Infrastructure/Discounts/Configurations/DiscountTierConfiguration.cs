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
        builder.HasIndex(x => new { x.DiscountId, x.ThresholdFrom });
        builder.Ignore(x => x.MinQuantity);
        builder.Ignore(x => x.MaxQuantity);
        builder.Ignore(x => x.Value);
        builder.Ignore(x => x.EffectiveMinimum);
        builder.Property(x => x.ThresholdFrom).HasPrecision(18, 6);
        builder.Property(x => x.ThresholdTo).HasPrecision(18, 6);
        builder.Property(x => x.RewardKind).HasConversion<string>().HasMaxLength(20);
        builder.Property(x => x.Percent).HasColumnName("PercentValue").HasPrecision(9, 4);
        builder.Property(x => x.FixedAmount).HasPrecision(18, 2);
        builder.HasMany(x => x.GiftOptions)
            .WithOne(x => x.Tier)
            .HasForeignKey(x => x.TierId)
            .OnDelete(DeleteBehavior.Cascade);
        builder.Navigation(x => x.GiftOptions).HasField("_giftOptions");
    }
}
