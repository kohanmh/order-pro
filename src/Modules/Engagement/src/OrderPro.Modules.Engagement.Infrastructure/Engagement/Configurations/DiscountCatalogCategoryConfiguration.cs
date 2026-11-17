using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using OrderPro.Modules.Engagement.Domain.Discounts;

namespace OrderPro.Modules.Engagement.Infrastructure.Engagement.Configurations;

internal sealed class DiscountCatalogCategoryConfiguration : IEntityTypeConfiguration<DiscountCatalogCategory>
{
    public void Configure(EntityTypeBuilder<DiscountCatalogCategory> builder)
    {
        builder.ToTable("DiscountCatalogCategories");
        builder.HasKey(x => x.Id);
        builder.HasIndex(x => new { x.DiscountId, x.CategoryId }).IsUnique();
    }
}
