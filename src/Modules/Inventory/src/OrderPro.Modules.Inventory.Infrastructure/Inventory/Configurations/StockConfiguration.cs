using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using OrderPro.Modules.Inventory.Domain.Stock;

namespace OrderPro.Modules.Inventory.Infrastructure.Inventory.Configurations;

internal sealed class StockConfiguration : IEntityTypeConfiguration<Stock>
{
    public void Configure(EntityTypeBuilder<Stock> builder)
    {
        builder.ToTable("Stocks");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.OnHandQuantity).HasPrecision(12, 2);
        builder.Property(x => x.ReservedQuantity).HasPrecision(12, 2);
        builder.Property(x => x.DistributorReservedQuantity).HasPrecision(12, 2).HasDefaultValue(0m);
        builder.Property(x => x.QuarantinedQuantity).HasPrecision(12, 2);
        builder.Property(x => x.RowVersion).IsRowVersion();
        builder.Ignore(x => x.AvailableQuantity);

        builder.HasOne(x => x.Warehouse)
            .WithMany()
            .HasForeignKey(x => x.WarehouseId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
