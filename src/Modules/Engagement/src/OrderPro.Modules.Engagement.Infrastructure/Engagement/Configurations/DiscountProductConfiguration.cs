using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using OrderPro.Modules.Engagement.Domain.Discounts;

namespace OrderPro.Modules.Engagement.Infrastructure.Engagement.Configurations;

internal sealed class DiscountProductConfiguration : IEntityTypeConfiguration<DiscountProduct>
{
    public void Configure(EntityTypeBuilder<DiscountProduct> builder)
    {
        builder.ToTable("DiscountProducts");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Quantity).HasDefaultValue(0);
        builder.HasIndex(x => new { x.DiscountId, x.ProductId }).IsUnique();
    }
}
