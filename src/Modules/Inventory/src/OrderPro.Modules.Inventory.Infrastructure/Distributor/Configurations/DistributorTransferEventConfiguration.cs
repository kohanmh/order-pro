using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using OrderPro.Modules.Inventory.Domain.Distributor;
using OrderPro.Modules.Inventory.Domain.Stock;

namespace OrderPro.Modules.Inventory.Infrastructure.Distributor.Configurations;

internal sealed class DistributorTransferEventConfiguration : IEntityTypeConfiguration<DistributorTransferEvent>
{
    public void Configure(EntityTypeBuilder<DistributorTransferEvent> builder)
    {
        builder.ToTable("DistributorTransferEvents");
        builder.Ignore(x => x.EventId);
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).HasColumnName("EventId").ValueGeneratedNever();
        builder.Property(x => x.EventType).HasMaxLength(60).IsRequired();
        builder.Property(x => x.Payload).IsRequired();
        builder.Property(x => x.LastError).HasMaxLength(1000);
        builder.Property(x => x.RowVersion).IsRowVersion();
        builder.HasIndex(x => new { x.BatchId, x.VendorOrderId, x.EventType }).IsUnique();
    }
}

