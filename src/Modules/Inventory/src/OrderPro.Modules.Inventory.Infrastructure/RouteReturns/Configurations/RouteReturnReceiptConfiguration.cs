using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using OrderPro.Modules.Inventory.Domain.RouteReturns;

namespace OrderPro.Modules.Inventory.Infrastructure.RouteReturns.Configurations;

internal sealed class RouteReturnReceiptConfiguration : IEntityTypeConfiguration<RouteReturnReceipt>
{
    public void Configure(EntityTypeBuilder<RouteReturnReceipt> builder)
    {
        builder.ToTable("RouteReturnReceipts");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.SellableQuantity).HasPrecision(12, 2);
        builder.Property(x => x.DamagedQuantity).HasPrecision(12, 2);
        builder.Property(x => x.IdempotencyKey).HasMaxLength(OrderPro.BuildingBlocks.Domain.IdempotencyKey.MaxLength).IsRequired();
        builder.Property(x => x.RequestFingerprint).HasMaxLength(OrderPro.BuildingBlocks.Application.Idempotency.IdempotencyFingerprintCapacity.MaxLength).IsFixedLength().IsRequired();

        builder.HasOne(x => x.Reservation)
            .WithMany()
            .HasForeignKey(x => x.ReservationId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(x => x.OriginalLot)
            .WithMany()
            .HasForeignKey(x => x.OriginalLotId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
