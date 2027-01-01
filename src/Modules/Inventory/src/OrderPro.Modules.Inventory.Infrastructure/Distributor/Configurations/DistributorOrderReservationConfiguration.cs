using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using OrderPro.Modules.Inventory.Domain.Distributor;
using OrderPro.Modules.Inventory.Domain.Stock;

namespace OrderPro.Modules.Inventory.Infrastructure.Distributor.Configurations;

internal sealed class DistributorOrderReservationConfiguration : IEntityTypeConfiguration<DistributorOrderReservation>
{
    public void Configure(EntityTypeBuilder<DistributorOrderReservation> builder)
    {
        builder.ToTable("DistributorOrderReservations");
        builder.Ignore(x => x.OrderLineId);
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).HasColumnName("OrderLineId").ValueGeneratedNever();
        builder.Property(x => x.Quantity).HasPrecision(12, 2);
        builder.Property(x => x.ReservationState).HasConversion<byte>();
        builder.Property(x => x.CloseReason).HasMaxLength(100);
        builder.Property(x => x.RowVersion).IsRowVersion();
        builder.HasOne<DistributorOrderTransfer>()
            .WithMany()
            .HasForeignKey(x => x.VendorOrderId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Stock>()
            .WithMany()
            .HasForeignKey(x => x.StockId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

