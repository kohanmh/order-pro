using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using OrderPro.Modules.Inventory.Domain.Lots;
using OrderPro.Modules.Inventory.Domain.Stock;

namespace OrderPro.Modules.Inventory.Infrastructure.Reservations.Configurations;

internal sealed class StockReservationLotAllocationConfiguration : IEntityTypeConfiguration<StockReservationLotAllocation>
{
    public void Configure(EntityTypeBuilder<StockReservationLotAllocation> builder)
    {
        builder.ToTable("StockReservationLotAllocations");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Quantity).HasPrecision(12, 2);
        builder.Property(x => x.Status).HasMaxLength(20).IsRequired();
        builder.Property(x => x.RowVersion).IsRowVersion();

        builder.HasOne<StockReservation>()
            .WithMany()
            .HasForeignKey(x => x.ReservationId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<InventoryLot>()
            .WithMany()
            .HasForeignKey(x => x.LotId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
