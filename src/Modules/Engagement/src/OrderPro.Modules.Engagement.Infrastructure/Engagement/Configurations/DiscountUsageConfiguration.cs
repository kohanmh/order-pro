using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using OrderPro.Modules.Engagement.Domain.Discounts;

namespace OrderPro.Modules.Engagement.Infrastructure.Engagement.Configurations;

internal sealed class DiscountUsageConfiguration : IEntityTypeConfiguration<DiscountUsage>
{
    public void Configure(EntityTypeBuilder<DiscountUsage> builder)
    {
        builder.ToTable("DiscountUsages");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Amount).HasPrecision(18, 2);
        builder.Property(x => x.Description).HasMaxLength(2000).IsRequired();
        builder.HasIndex(x => new { x.PromotionId, x.CreatedAtUtc });
        builder.HasIndex(x => new { x.DiscountId, x.CreatedAtUtc });
        builder.HasIndex(x => new { x.OrderId, x.PromotionId }).HasFilter("[PromotionId] IS NOT NULL");
        builder.HasIndex(x => new { x.OrderId, x.DiscountId }).IsUnique().HasFilter("[DiscountId] IS NOT NULL");
        builder.HasOne(x => x.Promotion)
            .WithMany()
            .HasForeignKey(x => x.PromotionId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(x => x.Discount)
            .WithMany()
            .HasForeignKey(x => x.DiscountId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
