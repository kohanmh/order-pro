using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using OrderPro.Modules.Inventory.Domain.Documents;
using OrderPro.Modules.Inventory.Domain.Lots;
using OrderPro.Modules.Inventory.Domain.RouteReturns;
using OrderPro.Modules.Inventory.Domain.Stock;
using OrderPro.Modules.Inventory.Domain.Warehouses;

namespace OrderPro.Modules.Inventory.Infrastructure.Inventory.Configurations;

internal sealed class PurchaseReceiptConfiguration : IEntityTypeConfiguration<PurchaseReceipt>
{
    public void Configure(EntityTypeBuilder<PurchaseReceipt> builder)
    {
        builder.ToTable("PurchaseReceipts");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.ReceiptNumber).HasMaxLength(60).IsRequired();
        builder.Property(x => x.SupplierDocumentNumber).HasMaxLength(100);
        builder.Property(x => x.Status).HasConversion<string>().HasMaxLength(20);
        builder.Property(x => x.RowVersion).IsRowVersion();
        builder.HasIndex(x => x.ReceiptNumber).IsUnique();
        builder.Navigation(x => x.Lines).HasField("_lines");
        builder.HasOne(x => x.Warehouse)
            .WithMany()
            .HasForeignKey(x => x.WarehouseId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasMany(x => x.Lines)
            .WithOne(x => x.Receipt)
            .HasForeignKey(x => x.ReceiptId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class PurchaseReceiptLineConfiguration : IEntityTypeConfiguration<PurchaseReceiptLine>
{
    public void Configure(EntityTypeBuilder<PurchaseReceiptLine> builder)
    {
        builder.ToTable("PurchaseReceiptLines");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.LotNumber).HasMaxLength(100).IsRequired();
        builder.Property(x => x.Quantity).HasPrecision(12, 2);
        builder.Property(x => x.UnitCost).HasPrecision(15, 2);
        builder.HasIndex(x => new { x.ReceiptId, x.ProductId, x.LotNumber }).IsUnique();
    }
}

internal sealed class StockTransferConfiguration : IEntityTypeConfiguration<StockTransfer>
{
    public void Configure(EntityTypeBuilder<StockTransfer> builder)
    {
        builder.ToTable("StockTransfers");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.TransferNumber).HasMaxLength(60).IsRequired();
        builder.Property(x => x.Status).HasConversion<string>().HasMaxLength(20);
        builder.Property(x => x.RowVersion).IsRowVersion();
        builder.HasIndex(x => x.TransferNumber).IsUnique();
        builder.Navigation(x => x.Lines).HasField("_lines");
        builder.HasOne(x => x.SourceWarehouse)
            .WithMany()
            .HasForeignKey(x => x.SourceWarehouseId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(x => x.DestinationWarehouse)
            .WithMany()
            .HasForeignKey(x => x.DestinationWarehouseId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasMany(x => x.Lines)
            .WithOne(x => x.Transfer)
            .HasForeignKey(x => x.TransferId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class StockTransferLineConfiguration : IEntityTypeConfiguration<StockTransferLine>
{
    public void Configure(EntityTypeBuilder<StockTransferLine> builder)
    {
        builder.ToTable("StockTransferLines");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Quantity).HasPrecision(12, 2);
        builder.HasIndex(x => new { x.TransferId, x.ProductId, x.LotId }).IsUnique();
        builder.HasOne(x => x.Lot)
            .WithMany()
            .HasForeignKey(x => x.LotId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class CycleCountConfiguration : IEntityTypeConfiguration<CycleCount>
{
    public void Configure(EntityTypeBuilder<CycleCount> builder)
    {
        builder.ToTable("CycleCounts");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.CountNumber).HasMaxLength(60).IsRequired();
        builder.Property(x => x.Status).HasConversion<string>().HasMaxLength(20);
        builder.Property(x => x.RowVersion).IsRowVersion();
        builder.HasIndex(x => x.CountNumber).IsUnique();
        builder.Navigation(x => x.Lines).HasField("_lines");
        builder.HasOne(x => x.Warehouse)
            .WithMany()
            .HasForeignKey(x => x.WarehouseId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasMany(x => x.Lines)
            .WithOne(x => x.CycleCount)
            .HasForeignKey(x => x.CycleCountId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class CycleCountLineConfiguration : IEntityTypeConfiguration<CycleCountLine>
{
    public void Configure(EntityTypeBuilder<CycleCountLine> builder)
    {
        builder.ToTable("CycleCountLines");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.CountedQuantity).HasPrecision(12, 2);
        builder.Property(x => x.SystemQuantity).HasPrecision(12, 2);
        builder.Property(x => x.VarianceQuantity).HasPrecision(12, 2);
        builder.Property(x => x.Reason).HasMaxLength(500);
        builder.HasIndex(x => new { x.CycleCountId, x.LotId }).IsUnique();
        builder.HasOne(x => x.Lot)
            .WithMany()
            .HasForeignKey(x => x.LotId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class InventoryOperationConfiguration : IEntityTypeConfiguration<InventoryOperation>
{
    public void Configure(EntityTypeBuilder<InventoryOperation> builder)
    {
        builder.ToTable("InventoryOperations");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Operation).HasMaxLength(50).IsRequired();
        builder.Property(x => x.IdempotencyKey).HasMaxLength(160).IsRequired();
        builder.Property(x => x.RequestFingerprint).HasMaxLength(64).IsFixedLength().IsRequired();
        builder.HasIndex(x => new { x.Operation, x.IdempotencyKey }).IsUnique();
    }
}

internal sealed class RouteReturnReceiptConfiguration : IEntityTypeConfiguration<RouteReturnReceipt>
{
    public void Configure(EntityTypeBuilder<RouteReturnReceipt> builder)
    {
        builder.ToTable("RouteReturnReceipts");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.SellableQuantity).HasPrecision(12, 2);
        builder.Property(x => x.DamagedQuantity).HasPrecision(12, 2);
        builder.Property(x => x.IdempotencyKey).HasMaxLength(160).IsRequired();
        builder.Property(x => x.RequestFingerprint).HasMaxLength(64).IsFixedLength().IsRequired();
        builder.HasIndex(x => x.IdempotencyKey).IsUnique();
        builder.HasIndex(x => x.ReservationId);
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
