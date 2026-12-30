using OrderPro.Modules.Ordering.Domain.DeliveryAssignments;
using OrderPro.Modules.Ordering.Domain.Orders;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace OrderPro.Modules.Ordering.Infrastructure.Orders.Configurations;

internal sealed class OrderConfiguration : IEntityTypeConfiguration<Order>
{
    public void Configure(EntityTypeBuilder<Order> builder)
    {
        builder.ToTable("Orders");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Status).HasConversion<int>();
        builder.Property(x => x.InventoryReservationMode).HasConversion<byte>().HasDefaultValue(InventoryReservationMode.LegacyAsync);
        builder.Property(x => x.Currency).HasMaxLength(3).IsRequired();
        builder.Property(x => x.CreatedByUserId);
        builder.Property(x => x.VisitId);
        builder.Property(x => x.DeliveryAddressSnapshot).HasMaxLength(2000).IsRequired();
        builder.Property(x => x.RecipientNameSnapshot).HasMaxLength(200).IsRequired();
        builder.Property(x => x.RecipientPhoneSnapshot).HasMaxLength(30).IsRequired();
        builder.Property(x => x.CustomerNameSnapshot).HasMaxLength(300).IsRequired();
        builder.Property(x => x.StoreNameSnapshot).HasMaxLength(300).IsRequired();
        builder.Property(x => x.VendorNameSnapshot).HasMaxLength(300).IsRequired();
        builder.Property(x => x.CustomerNationalCodeSnapshot).IsRequired();
        builder.Property(x => x.CustomerEconomicCodeSnapshot).IsRequired();
        builder.Property(x => x.CustomerAddressSnapshot).IsRequired();
        builder.Property(x => x.CustomerPostalCodeSnapshot).IsRequired();
        builder.Property(x => x.StoreAddressSnapshot).IsRequired();
        builder.Property(x => x.TrackingCode).HasMaxLength(50).IsRequired(false);
        builder.Property(x => x.P_SaleDocState).HasColumnType("nvarchar(50)");
        builder.Property(x => x.P_SaleDocDesc).HasColumnType("nvarchar(500)");
        builder.Property(x => x.P_whDisDate).HasColumnType("nvarchar(50)");
        builder.Property(x => x.P_DistName).HasColumnType("nvarchar(500)");
        builder.Property(x => x.P_whDisCode).HasColumnType("nvarchar(250)");
        builder.Property(x => x.P_DriverName).HasColumnType("nvarchar(500)");
        builder.Property(x => x.P_DistID).HasColumnType("decimal(18,3)");
        builder.Property(x => x.P_DriverID).HasColumnType("decimal(18,3)");
        builder.Property(x => x.P_SaledocID).HasColumnType("nvarchar(250)");
        builder.Property(x => x.P_SaleDocCode).HasColumnType("nvarchar(250)");
        builder.Property(x => x.DistributorOTP).HasColumnType("bigint");
        builder.Property(x => x.DistributorOTPVerfiy).HasColumnType("datetime");
        builder.Property(x => x.RowVersion).IsRowVersion();

        builder.Navigation(x => x.Lines).HasField("_lines");
        builder.Navigation(x => x.StatusHistory).HasField("_statusHistory");
        builder.Navigation(x => x.VendorOrders).HasField("_vendorOrders");
        builder.Navigation(x => x.Shipments).HasField("_shipments");
        builder.Navigation(x => x.ReturnRequests).HasField("_returnRequests");

        builder.HasMany(x => x.Lines)
            .WithOne(x => x.Order)
            .HasForeignKey(x => x.OrderId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasMany(x => x.StatusHistory)
            .WithOne(x => x.Order)
            .HasForeignKey(x => x.OrderId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasMany(x => x.VendorOrders)
            .WithOne(x => x.Order)
            .HasForeignKey(x => x.OrderId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasMany(x => x.Shipments)
            .WithOne(x => x.Order)
            .HasForeignKey(x => x.OrderId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasMany(x => x.ReturnRequests)
            .WithOne(x => x.Order)
            .HasForeignKey(x => x.OrderId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(x => x.DeliveryAssignment)
            .WithOne(x => x.Order)
            .HasForeignKey<DeliveryAssignment>(x => x.OrderId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
