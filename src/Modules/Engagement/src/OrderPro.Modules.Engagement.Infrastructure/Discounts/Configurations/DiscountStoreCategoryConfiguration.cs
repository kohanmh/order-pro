using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using OrderPro.Modules.Engagement.Domain.Discounts;

namespace OrderPro.Modules.Engagement.Infrastructure.Discounts.Configurations;

internal sealed class DiscountStoreCategoryConfiguration : IEntityTypeConfiguration<DiscountStoreCategory>
{
    public void Configure(EntityTypeBuilder<DiscountStoreCategory> builder)
    {
        builder.ToTable("DiscountStoreCategories");
        builder.HasKey(x => x.Id);
    }
}
