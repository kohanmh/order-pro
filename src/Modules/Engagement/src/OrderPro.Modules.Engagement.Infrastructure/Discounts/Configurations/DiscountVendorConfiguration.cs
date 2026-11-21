using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using OrderPro.Modules.Engagement.Domain.Discounts;

namespace OrderPro.Modules.Engagement.Infrastructure.Discounts.Configurations;

internal sealed class DiscountVendorConfiguration : IEntityTypeConfiguration<DiscountVendor>
{
    public void Configure(EntityTypeBuilder<DiscountVendor> builder)
    {
        builder.ToTable("DiscountVendors");
        builder.HasKey(x => x.Id);
    }
}
