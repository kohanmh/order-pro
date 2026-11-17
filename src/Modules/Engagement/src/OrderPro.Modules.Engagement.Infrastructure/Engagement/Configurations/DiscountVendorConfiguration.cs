using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using OrderPro.Modules.Engagement.Domain.Discounts;

namespace OrderPro.Modules.Engagement.Infrastructure.Engagement.Configurations;

internal sealed class DiscountVendorConfiguration : IEntityTypeConfiguration<DiscountVendor>
{
    public void Configure(EntityTypeBuilder<DiscountVendor> builder)
    {
        builder.ToTable("DiscountVendors");
        builder.HasKey(x => x.Id);
        builder.HasIndex(x => new { x.DiscountId, x.VendorId }).IsUnique();
    }
}
