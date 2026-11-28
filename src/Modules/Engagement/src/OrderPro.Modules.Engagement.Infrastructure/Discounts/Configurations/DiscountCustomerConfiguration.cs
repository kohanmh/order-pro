using OrderPro.Modules.Engagement.Domain.Discounts.DiscountCustomers;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace OrderPro.Modules.Engagement.Infrastructure.Discounts.Configurations;

internal sealed class DiscountCustomerConfiguration : IEntityTypeConfiguration<DiscountCustomer>
{
    public void Configure(EntityTypeBuilder<DiscountCustomer> builder)
    {
        builder.ToTable("DiscountCustomers");
        builder.HasKey(x => x.Id);
    }
}
