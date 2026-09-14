using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using OrderPro.Modules.Ordering.Domain.Routing;

namespace OrderPro.Modules.Ordering.Infrastructure.Ordering.Configurations;

internal sealed class DeliverySlotConfiguration : IEntityTypeConfiguration<DeliverySlot>
{
    public void Configure(EntityTypeBuilder<DeliverySlot> builder)
    {
        builder.ToTable("DeliverySlots");
        builder.HasKey(x => x.Id);
        builder.Ignore(x => x.RemainingCapacity);
        builder.Property(x => x.RowVersion).IsRowVersion();
        builder.HasIndex(x => new { x.VendorBranchId, x.ServiceDate, x.StartsAt, x.EndsAt }).IsUnique();
        builder.HasIndex(x => new { x.ServiceDate, x.IsActive });
    }
}

internal sealed class DeliveryRouteConfiguration : IEntityTypeConfiguration<DeliveryRoute>
{
    public void Configure(EntityTypeBuilder<DeliveryRoute> builder)
    {
        builder.ToTable("DeliveryRoutes");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.RouteNumber).HasMaxLength(60).IsRequired();
        builder.Property(x => x.VehicleNumber).HasMaxLength(50).IsRequired();
        builder.Property(x => x.Status).HasConversion<string>().HasMaxLength(20);
        builder.Property(x => x.RowVersion).IsRowVersion();
        builder.HasIndex(x => x.RouteNumber).IsUnique();
        builder.HasIndex(x => new { x.DriverId, x.ServiceDate, x.Status });
    }
}

internal sealed class RouteStopConfiguration : IEntityTypeConfiguration<RouteStop>
{
    public void Configure(EntityTypeBuilder<RouteStop> builder)
    {
        builder.ToTable("RouteStops");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Status).HasConversion<string>().HasMaxLength(20);
        builder.Property(x => x.DeliveryAddressSnapshot).HasMaxLength(2000).IsRequired();
        builder.Property(x => x.RecipientName).HasMaxLength(200).IsRequired();
        builder.Property(x => x.RecipientPhone).HasMaxLength(30).IsRequired();
        builder.Property(x => x.ProofSignatureObjectKey).HasMaxLength(1000);
        builder.Property(x => x.ProofPhotoObjectKey).HasMaxLength(1000);
        builder.Property(x => x.Latitude).HasPrecision(9, 6);
        builder.Property(x => x.Longitude).HasPrecision(9, 6);
        builder.Property(x => x.FailureReason).HasMaxLength(1000).IsRequired();
        builder.Property(x => x.RowVersion).IsRowVersion();
        builder.HasIndex(x => new { x.RouteId, x.Sequence }).IsUnique();
        builder.HasIndex(x => x.OrderId).IsUnique();
        builder.HasOne(x => x.Route)
            .WithMany()
            .HasForeignKey(x => x.RouteId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class RoutingOperationConfiguration : IEntityTypeConfiguration<RoutingOperation>
{
    public void Configure(EntityTypeBuilder<RoutingOperation> builder)
    {
        builder.ToTable("RoutingOperations");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Operation).HasMaxLength(50).IsRequired();
        builder.Property(x => x.IdempotencyKey).HasMaxLength(160).IsRequired();
        builder.Property(x => x.RequestFingerprint).HasMaxLength(64).IsFixedLength().IsRequired();
        builder.HasIndex(x => new { x.Operation, x.IdempotencyKey }).IsUnique();
    }
}
