using OrderPro.Modules.Engagement.Domain.Discounts.DiscountVendors;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace OrderPro.Modules.Engagement.Infrastructure.Discounts.Configurations;

internal sealed class DiscountVendorConfiguration : IEntityTypeConfiguration<DiscountVendor>
{
    public void Configure(EntityTypeBuilder<DiscountVendor> builder)
    {
        builder.ToTable("DiscountVendors");
        builder.HasKey(x => x.Id);
        builder.HasIndex(x => x.DiscountId);
        builder.HasIndex(x => new { x.DiscountId, x.VendorId });
        builder.HasIndex(x => new { x.VendorId, x.DiscountId });
    }
}
