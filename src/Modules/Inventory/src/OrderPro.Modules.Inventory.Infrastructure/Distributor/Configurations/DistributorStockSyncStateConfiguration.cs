using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using OrderPro.Modules.Inventory.Domain.Distributor;
using OrderPro.Modules.Inventory.Domain.Stock;

namespace OrderPro.Modules.Inventory.Infrastructure.Distributor.Configurations;

internal sealed class DistributorStockSyncStateConfiguration : IEntityTypeConfiguration<DistributorStockSyncState>
{
    public void Configure(EntityTypeBuilder<DistributorStockSyncState> builder)
    {
        builder.ToTable("DistributorStockSyncState");
        builder.Ignore(x => x.VendorBranchId);
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).HasColumnName("VendorBranchId").ValueGeneratedNever();
        builder.Property(x => x.RowVersion).IsRowVersion();
    }
}

