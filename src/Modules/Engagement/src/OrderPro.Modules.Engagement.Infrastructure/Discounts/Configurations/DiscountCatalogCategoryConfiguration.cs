using OrderPro.Modules.Engagement.Domain.Discounts.DiscountCatalogCategories;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace OrderPro.Modules.Engagement.Infrastructure.Discounts.Configurations;

internal sealed class DiscountCatalogCategoryConfiguration : IEntityTypeConfiguration<DiscountCatalogCategory>
{
    public void Configure(EntityTypeBuilder<DiscountCatalogCategory> builder)
    {
        builder.ToTable("DiscountCatalogCategories");
        builder.HasKey(x => x.Id);
        builder.HasIndex(x => x.DiscountId);
        builder.HasIndex(x => new { x.DiscountId, x.CategoryId });
    }
}
