using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using OrderPro.Modules.Engagement.Domain.Discounts;

namespace OrderPro.Modules.Engagement.Infrastructure.Engagement.Configurations;

internal sealed class DiscountTierConfiguration : IEntityTypeConfiguration<DiscountTier>
{
    public void Configure(EntityTypeBuilder<DiscountTier> builder)
    {
        builder.ToTable("DiscountTiers");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.MinAmount).HasPrecision(18, 2);
        builder.Property(x => x.MaxAmount).HasPrecision(18, 2);
        builder.Property(x => x.Value).HasPrecision(18, 2);
        builder.HasIndex(x => new { x.DiscountId, x.MinQuantity, x.MinAmount }).IsUnique();
    }
}
