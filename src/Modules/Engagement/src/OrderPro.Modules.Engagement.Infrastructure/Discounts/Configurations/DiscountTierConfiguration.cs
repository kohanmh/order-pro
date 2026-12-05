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
        builder.Property(x => x.MinAmount).HasPrecision(18, 2);
        builder.Property(x => x.MaxAmount).HasPrecision(18, 2);
        builder.Property(x => x.Value).HasPrecision(18, 2);
        // Exact fractional carton bounds; null on piece tiers. Schema is added by the
        // AddCartonVolumeDiscountTierFractions migration (applied separately).
        builder.Property(x => x.MinQuantityNumerator);
        builder.Property(x => x.MinQuantityDenominator);
        builder.Property(x => x.MaxQuantityNumerator);
        builder.Property(x => x.MaxQuantityDenominator);
    }
}
