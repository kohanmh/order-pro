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
        builder.HasKey(x => x.VendorOrderId);
        builder.Property(x => x.TransferState).HasConversion<byte>();
        builder.Property(x => x.ExternalOrderId).HasMaxLength(100);
        builder.Property(x => x.ExternalInvoiceId).HasMaxLength(100);
        builder.Property(x => x.ExternalInvoiceNumber).HasMaxLength(100);
        builder.Property(x => x.ExternalStatusCode).HasMaxLength(100);
        builder.Property(x => x.ExternalStatusDescription).HasMaxLength(500);
        builder.Property(x => x.RowVersion).IsRowVersion();
    }
}

internal sealed class DistributorOrderReservationConfiguration : IEntityTypeConfiguration<DistributorOrderReservation>
{
    public void Configure(EntityTypeBuilder<DistributorOrderReservation> builder)
    {
        builder.ToTable("DistributorOrderReservations");
        builder.HasKey(x => x.OrderLineId);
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

internal sealed class DistributorStockSyncStateConfiguration : IEntityTypeConfiguration<DistributorStockSyncState>
{
    public void Configure(EntityTypeBuilder<DistributorStockSyncState> builder)
    {
        builder.ToTable("DistributorStockSyncState");
        builder.HasKey(x => x.VendorBranchId);
        builder.Property(x => x.RowVersion).IsRowVersion();
    }
}

internal sealed class DistributorStockSyncBatchConfiguration : IEntityTypeConfiguration<DistributorStockSyncBatch>
{
    public void Configure(EntityTypeBuilder<DistributorStockSyncBatch> builder)
    {
        builder.ToTable("DistributorStockSyncBatches");
        builder.HasKey(x => x.BatchId);
        builder.Property(x => x.PayloadHash).HasMaxLength(32).IsRequired();
        builder.HasIndex(x => new { x.VendorBranchId, x.SourceSequence }).IsUnique();
    }
}

internal sealed class DistributorTransferEventConfiguration : IEntityTypeConfiguration<DistributorTransferEvent>
{
    public void Configure(EntityTypeBuilder<DistributorTransferEvent> builder)
    {
        builder.ToTable("DistributorTransferEvents");
        builder.HasKey(x => x.EventId);
        builder.Property(x => x.EventType).HasMaxLength(60).IsRequired();
        builder.Property(x => x.Payload).IsRequired();
        builder.Property(x => x.LastError).HasMaxLength(1000);
        builder.Property(x => x.RowVersion).IsRowVersion();
        builder.HasIndex(x => new { x.BatchId, x.VendorOrderId, x.EventType }).IsUnique();
    }
}

internal sealed class DistributorDispatchBatchConfiguration : IEntityTypeConfiguration<DistributorDispatchBatch>
{
    public void Configure(EntityTypeBuilder<DistributorDispatchBatch> builder)
    {
        builder.ToTable("DistributorDispatchBatches");
        builder.HasKey(x => x.DispatchToken);
    }
}

internal sealed class DistributorDispatchBatchItemConfiguration : IEntityTypeConfiguration<DistributorDispatchBatchItem>
{
    public void Configure(EntityTypeBuilder<DistributorDispatchBatchItem> builder)
    {
        builder.ToTable("DistributorDispatchBatchItems");
        builder.HasKey(x => new { x.DispatchToken, x.VendorOrderId });
        builder.HasOne<DistributorDispatchBatch>()
            .WithMany()
            .HasForeignKey(x => x.DispatchToken)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<DistributorOrderTransfer>()
            .WithMany()
            .HasForeignKey(x => x.VendorOrderId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
