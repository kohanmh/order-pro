using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using OrderPro.Modules.Ordering.Domain.Shipments;

namespace OrderPro.Modules.Ordering.Infrastructure.Ordering.Configurations;

internal sealed class ShipmentConfiguration : IEntityTypeConfiguration<Shipment>
{
    public void Configure(EntityTypeBuilder<Shipment> builder)
    {
        builder.ToTable("Shipments");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.ShipmentNumber).HasMaxLength(60).IsRequired();
        builder.Property(x => x.WarehouseCode).HasMaxLength(50).IsRequired();
        builder.Property(x => x.Status).HasConversion<string>().HasMaxLength(20);
        builder.Property(x => x.RowVersion).IsRowVersion();
        builder.HasIndex(x => x.ShipmentNumber).IsUnique();
        builder.HasIndex(x => new { x.OrderId, x.Status });
        builder.HasOne(x => x.RouteStop)
            .WithMany()
            .HasForeignKey(x => x.RouteStopId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class ProductSubstitutionConfiguration : IEntityTypeConfiguration<ProductSubstitution>
{
    public void Configure(EntityTypeBuilder<ProductSubstitution> builder)
    {
        builder.ToTable("ProductSubstitutions");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Status).HasConversion<string>().HasMaxLength(20);
        builder.Property(x => x.Reason).HasMaxLength(1000).IsRequired();
        builder.HasIndex(x => new { x.OrderLineId, x.Status });
        builder.HasOne(x => x.OrderLine)
            .WithMany()
            .HasForeignKey(x => x.OrderLineId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class ShipmentItemConfiguration : IEntityTypeConfiguration<ShipmentItem>
{
    public void Configure(EntityTypeBuilder<ShipmentItem> builder)
    {
        builder.ToTable("ShipmentItems");
        builder.HasKey(x => x.Id);
        builder.HasIndex(x => new { x.ShipmentId, x.OrderLineId, x.SubstitutionId }).IsUnique();
        builder.HasOne(x => x.Shipment)
            .WithMany()
            .HasForeignKey(x => x.ShipmentId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(x => x.Substitution)
            .WithMany()
            .HasForeignKey(x => x.SubstitutionId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class ShipmentAllocationConfiguration : IEntityTypeConfiguration<ShipmentAllocation>
{
    public void Configure(EntityTypeBuilder<ShipmentAllocation> builder)
    {
        builder.ToTable("ShipmentAllocations");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Quantity).HasPrecision(12, 2);
        builder.Property(x => x.LotNumberSnapshot).HasMaxLength(100).IsRequired();
        builder.HasIndex(x => new { x.ShipmentItemId, x.ReservationId }).IsUnique();
        builder.HasOne(x => x.ShipmentItem)
            .WithMany()
            .HasForeignKey(x => x.ShipmentItemId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class OrderExceptionConfiguration : IEntityTypeConfiguration<OrderException>
{
    public void Configure(EntityTypeBuilder<OrderException> builder)
    {
        builder.ToTable("OrderExceptions");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.ExceptionType).HasConversion<string>().HasMaxLength(20);
        builder.Property(x => x.Status).HasConversion<string>().HasMaxLength(20);
        builder.Property(x => x.Description).HasMaxLength(1000).IsRequired();
        builder.HasIndex(x => new { x.OrderLineId, x.Status });
        builder.HasOne(x => x.OrderLine)
            .WithMany()
            .HasForeignKey(x => x.OrderLineId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
