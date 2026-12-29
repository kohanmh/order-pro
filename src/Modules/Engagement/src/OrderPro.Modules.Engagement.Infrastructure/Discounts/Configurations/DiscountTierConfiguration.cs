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
        builder.HasIndex(x => new { x.DiscountId, x.ThresholdFrom });
        builder.HasIndex(x => new { x.DiscountId, x.TierOrder }).IsUnique();
        builder.Ignore(x => x.MinQuantity);
        builder.Ignore(x => x.MaxQuantity);
        builder.Ignore(x => x.Value);
        builder.Ignore(x => x.EffectiveMinimum);
        builder.Ignore(x => x.ProductIds);
        builder.Property(x => x.TierOrder).IsRequired();
        builder.Property(x => x.CalculationBasis)
            .HasConversion(basis => basis.ToString(), value => ParseBasis(value))
            .HasMaxLength(10)
            .IsRequired();
        builder.Property(x => x.ThresholdFrom).HasPrecision(18, 6).IsRequired(false);
        builder.Property(x => x.ThresholdTo).HasPrecision(18, 6);
        builder.Property(x => x.MinDistinctProducts);
        builder.Property(x => x.MaxDistinctProducts);
        builder.Property(x => x.RewardKind).HasConversion<string>().HasMaxLength(20);
        builder.Property(x => x.Percent).HasColumnName("PercentValue").HasPrecision(9, 4);
        builder.Property(x => x.FixedAmount).HasPrecision(18, 2);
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

    private static VolumeCalculationBasis ParseBasis(string value) =>
        VolumeCalculationBases.TryParse(value, out VolumeCalculationBasis basis)
            ? basis
            : throw new FormatException($"Unknown volume calculation basis '{value}'.");
}
