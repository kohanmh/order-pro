using OrderPro.Modules.Engagement.Domain.Discounts.DiscountStoreCategories;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace OrderPro.Modules.Engagement.Infrastructure.Discounts.Configurations;

internal sealed class DiscountStoreCategoryConfiguration : IEntityTypeConfiguration<DiscountStoreCategory>
{
    public void Configure(EntityTypeBuilder<DiscountStoreCategory> builder)
    {
        builder.ToTable("DiscountStoreCategories");
        builder.HasKey(x => x.Id);
        builder.HasIndex(x => x.DiscountId);
        builder.HasIndex(x => new { x.DiscountId, x.StoreCategoryId });
    }
}
