using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using OrderPro.Modules.Engagement.Domain.Discounts;

namespace OrderPro.Modules.Engagement.Infrastructure.Discounts.Configurations;

internal sealed class DiscountCustomerCategoryConfiguration : IEntityTypeConfiguration<DiscountCustomerCategory>
{
    public void Configure(EntityTypeBuilder<DiscountCustomerCategory> builder)
    {
        builder.ToTable("DiscountCustomerCategories");
        builder.HasKey(x => x.Id);
    }
}
