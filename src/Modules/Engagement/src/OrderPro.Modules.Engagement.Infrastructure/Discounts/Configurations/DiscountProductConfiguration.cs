using OrderPro.Modules.Engagement.Domain.Discounts.DiscountProducts;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace OrderPro.Modules.Engagement.Infrastructure.Discounts.Configurations;

internal sealed class DiscountProductConfiguration : IEntityTypeConfiguration<DiscountProduct>
{
    public void Configure(EntityTypeBuilder<DiscountProduct> builder)
    {
        builder.ToTable("DiscountProducts");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Quantity).HasDefaultValue(0);
        builder.HasIndex(x => x.DiscountId);
        builder.HasIndex(x => new { x.DiscountId, x.ProductId });
        builder.HasIndex(x => new { x.ProductId, x.DiscountId });
    }
}
