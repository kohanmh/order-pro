using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using OrderPro.Modules.Catalog.Domain.ProductStockAlerts;

namespace OrderPro.Modules.Catalog.Infrastructure.ProductStockAlerts.Configurations;

internal sealed class ProductStockAlertConfiguration : IEntityTypeConfiguration<ProductStockAlert>
{
    public void Configure(EntityTypeBuilder<ProductStockAlert> builder)
    {
        builder.ToTable("ProductStockAlerts");
        builder.HasKey(alert => alert.Id);
        builder.Property(alert => alert.Status).HasConversion<int>();
        builder.Property(alert => alert.RowVersion).IsRowVersion();

        builder.HasIndex(alert => new { alert.VendorProductId, alert.UserId, alert.CustomerId, alert.StoreId })
            .IsUnique()
            .HasFilter("[Status] = 0");
    }
}
