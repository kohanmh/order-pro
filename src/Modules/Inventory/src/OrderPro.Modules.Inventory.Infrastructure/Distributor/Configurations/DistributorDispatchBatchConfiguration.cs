using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using OrderPro.Modules.Inventory.Domain.Distributor;
using OrderPro.Modules.Inventory.Domain.Stock;

namespace OrderPro.Modules.Inventory.Infrastructure.Distributor.Configurations;

internal sealed class DistributorDispatchBatchConfiguration : IEntityTypeConfiguration<DistributorDispatchBatch>
{
    public void Configure(EntityTypeBuilder<DistributorDispatchBatch> builder)
    {
        builder.ToTable("DistributorDispatchBatches");
        builder.Ignore(x => x.DispatchToken);
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).HasColumnName("DispatchToken").ValueGeneratedNever();
    }
}

