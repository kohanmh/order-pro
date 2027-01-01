using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using OrderPro.Modules.Ordering.Domain.Orders;
using OrderPro.Modules.Ordering.Infrastructure.Orders;

namespace OrderPro.Modules.Ordering.Infrastructure.Orders.Configurations;

internal sealed class DistributorVendorOrderStatusConfiguration : IEntityTypeConfiguration<DistributorVendorOrderStatus>
{
    public void Configure(EntityTypeBuilder<DistributorVendorOrderStatus> builder)
    {
        builder.ToTable("DistributorVendorOrderStatuses");
        builder.Ignore(x => x.VendorOrderId);
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).HasColumnName("VendorOrderId").ValueGeneratedNever();
        builder.Property(x => x.TransferState).HasMaxLength(60).IsRequired();
        builder.Property(x => x.ExternalOrderId).HasMaxLength(100);
        builder.Property(x => x.ExternalInvoiceId).HasMaxLength(100);
        builder.Property(x => x.ExternalInvoiceNumber).HasMaxLength(100);
        builder.Property(x => x.ExternalStatusCode).HasMaxLength(100);
        builder.Property(x => x.CompensationState).HasMaxLength(60).IsRequired();
        builder.Property(x => x.RowVersion).IsRowVersion();
    }
}
