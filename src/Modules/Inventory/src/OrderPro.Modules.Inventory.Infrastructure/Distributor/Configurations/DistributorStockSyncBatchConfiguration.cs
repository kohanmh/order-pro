using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using OrderPro.Modules.Inventory.Domain.Distributor;
using OrderPro.Modules.Inventory.Domain.Stock;

namespace OrderPro.Modules.Inventory.Infrastructure.Distributor.Configurations;

internal sealed class DistributorStockSyncBatchConfiguration : IEntityTypeConfiguration<DistributorStockSyncBatch>
{
    public void Configure(EntityTypeBuilder<DistributorStockSyncBatch> builder)
    {
        builder.ToTable("DistributorStockSyncBatches");
        builder.Ignore(x => x.BatchId);
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).HasColumnName("BatchId").ValueGeneratedNever();
        builder.Property(x => x.PayloadHash).HasMaxLength(32).IsRequired();
        builder.HasIndex(x => new { x.VendorBranchId, x.SourceSequence }).IsUnique();
    }
}

