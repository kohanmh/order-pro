using OrderPro.Modules.Engagement.Domain.Discounts.DiscountCustomerCategories;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace OrderPro.Modules.Engagement.Infrastructure.Discounts.Configurations;

internal sealed class DiscountCustomerCategoryConfiguration : IEntityTypeConfiguration<DiscountCustomerCategory>
{
    public void Configure(EntityTypeBuilder<DiscountCustomerCategory> builder)
    {
        builder.ToTable("DiscountCustomerCategories");
        builder.HasKey(x => x.Id);
        builder.HasIndex(x => x.DiscountId);
        builder.HasIndex(x => new { x.DiscountId, x.CustomerCategoryId });
    }
}
