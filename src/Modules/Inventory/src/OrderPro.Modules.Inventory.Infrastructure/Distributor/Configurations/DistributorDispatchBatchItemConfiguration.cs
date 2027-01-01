using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using OrderPro.Modules.Inventory.Domain.Distributor;
using OrderPro.Modules.Inventory.Domain.Stock;

namespace OrderPro.Modules.Inventory.Infrastructure.Distributor.Configurations;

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
