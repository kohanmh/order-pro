using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using OrderPro.Modules.Ordering.Domain.Shipments;

namespace OrderPro.Modules.Ordering.Infrastructure.Ordering.Configurations;

internal sealed class ShipmentAllocationConfiguration : IEntityTypeConfiguration<ShipmentAllocation>
{
    public void Configure(EntityTypeBuilder<ShipmentAllocation> builder)
    {
        builder.ToTable("ShipmentAllocations");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Quantity).HasPrecision(12, 2);
        builder.Property(x => x.LotNumberSnapshot).HasMaxLength(100).IsRequired();

        builder.HasOne(x => x.ShipmentItem)
            .WithMany()
            .HasForeignKey(x => x.ShipmentItemId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
