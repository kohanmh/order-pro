using OrderPro.Modules.Ordering.Domain.Orders.OrderVolumeGiftDecisions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace OrderPro.Modules.Ordering.Infrastructure.Orders;

internal sealed class OrderVolumeGiftDecisionConfiguration : IEntityTypeConfiguration<OrderVolumeGiftDecision>
{
    public void Configure(EntityTypeBuilder<OrderVolumeGiftDecision> builder)
    {
        builder.ToTable("OrderVolumeGiftDecisions");
        builder.HasKey(x => x.Id);
        builder.HasIndex(x => new { x.OrderId, x.DiscountId }).IsUnique();
    }
}
