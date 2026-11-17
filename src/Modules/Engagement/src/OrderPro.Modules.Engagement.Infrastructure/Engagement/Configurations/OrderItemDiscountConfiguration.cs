using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using OrderPro.Modules.Engagement.Domain.Discounts;

namespace OrderPro.Modules.Engagement.Infrastructure.Engagement.Configurations;

internal sealed class OrderItemDiscountConfiguration : IEntityTypeConfiguration<OrderItemDiscount>
{
    public void Configure(EntityTypeBuilder<OrderItemDiscount> builder)
    {
        builder.ToTable("OrderItemDiscounts");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Amount).HasPrecision(18, 2);
        builder.HasIndex(x => new { x.OrderItemId, x.PromotionId }).IsUnique().HasFilter("[PromotionId] IS NOT NULL");
        builder.HasIndex(x => new { x.OrderItemId, x.DiscountId }).IsUnique().HasFilter("[DiscountId] IS NOT NULL");
        builder.HasIndex(x => new { x.OrderId, x.PromotionId });
        builder.HasIndex(x => new { x.OrderId, x.DiscountId });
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
