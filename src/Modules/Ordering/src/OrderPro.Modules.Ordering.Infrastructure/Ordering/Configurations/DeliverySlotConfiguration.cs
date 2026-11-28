using OrderPro.Modules.Ordering.Domain.DeliverySlots;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace OrderPro.Modules.Ordering.Infrastructure.Ordering.Configurations;

internal sealed class DeliverySlotConfiguration : IEntityTypeConfiguration<DeliverySlot>
{
    public void Configure(EntityTypeBuilder<DeliverySlot> builder)
    {
        builder.ToTable("DeliverySlots");
        builder.HasKey(x => x.Id);
        builder.Ignore(x => x.RemainingCapacity);
        builder.Property(x => x.RowVersion).IsRowVersion();
    }
}
