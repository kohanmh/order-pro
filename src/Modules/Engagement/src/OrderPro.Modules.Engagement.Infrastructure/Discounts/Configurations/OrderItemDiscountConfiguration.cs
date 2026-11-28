using OrderPro.Modules.Engagement.Domain.Discounts;
using OrderPro.Modules.Engagement.Domain.DiscountUsages;
using OrderPro.Modules.Engagement.Domain.DiscountUsages.OrderItemDiscounts;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace OrderPro.Modules.Engagement.Infrastructure.Discounts.Configurations;

internal sealed class OrderItemDiscountConfiguration : IEntityTypeConfiguration<OrderItemDiscount>
{
    public void Configure(EntityTypeBuilder<OrderItemDiscount> builder)
    {
        builder.ToTable("OrderItemDiscounts");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Amount).HasPrecision(18, 2);

        builder.HasOne(x => x.DiscountUsage)
            .WithMany()
            .HasForeignKey(x => x.DiscountUsageId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(x => x.Discount)
            .WithMany()
            .HasForeignKey(x => x.DiscountId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
