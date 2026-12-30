using OrderPro.Modules.Engagement.Domain.Discounts.DiscountTiers;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace OrderPro.Modules.Engagement.Infrastructure.Discounts.Configurations;

internal sealed class DiscountTierProductConfiguration : IEntityTypeConfiguration<DiscountTierProduct>
{
    public void Configure(EntityTypeBuilder<DiscountTierProduct> builder)
    {
        builder.ToTable("DiscountTierProducts");
        builder.HasKey(x => x.Id);
        builder.HasIndex(x => new { x.DiscountTierId, x.ProductId }).IsUnique();
        builder.HasIndex(x => new { x.ProductId, x.DiscountTierId });
        builder.Property(x => x.MinQuantity);
        builder.Property(x => x.MaxQuantity);
        builder.Property(x => x.IsRequired).IsRequired();
        builder.HasOne(x => x.Tier)
            .WithMany(x => x.Products)
            .HasForeignKey(x => x.DiscountTierId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
