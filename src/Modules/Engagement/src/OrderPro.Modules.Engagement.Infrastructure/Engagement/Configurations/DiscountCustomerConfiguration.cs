using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using OrderPro.Modules.Engagement.Domain.Discounts;

namespace OrderPro.Modules.Engagement.Infrastructure.Engagement.Configurations;

internal sealed class DiscountCustomerConfiguration : IEntityTypeConfiguration<DiscountCustomer>
{
    public void Configure(EntityTypeBuilder<DiscountCustomer> builder)
    {
        builder.ToTable("DiscountCustomers");
        builder.HasKey(x => x.Id);
        builder.HasIndex(x => new { x.DiscountId, x.CustomerId }).IsUnique();
    }
}
