using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using OrderPro.Modules.Inventory.Domain.Distributor;
using OrderPro.Modules.Inventory.Domain.Stock;

namespace OrderPro.Modules.Inventory.Infrastructure.Distributor.Configurations;

internal sealed class DistributorOrderTransferConfiguration : IEntityTypeConfiguration<DistributorOrderTransfer>
{
    public void Configure(EntityTypeBuilder<DistributorOrderTransfer> builder)
    {
        builder.ToTable("DistributorOrderTransfers");
        builder.Ignore(x => x.VendorOrderId);
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).HasColumnName("VendorOrderId").ValueGeneratedNever();
        builder.Property(x => x.TransferState).HasConversion<byte>();
        builder.Property(x => x.ExternalOrderId).HasMaxLength(100);
        builder.Property(x => x.ExternalInvoiceId).HasMaxLength(100);
        builder.Property(x => x.ExternalInvoiceNumber).HasMaxLength(100);
        builder.Property(x => x.ExternalStatusCode).HasMaxLength(100);
        builder.Property(x => x.ExternalStatusDescription).HasMaxLength(500);
        builder.Property(x => x.RowVersion).IsRowVersion();
    }
}

