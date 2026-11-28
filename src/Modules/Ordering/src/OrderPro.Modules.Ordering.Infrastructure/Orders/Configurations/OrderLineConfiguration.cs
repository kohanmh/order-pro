using OrderPro.Modules.Ordering.Domain.Orders.OrderLines;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace OrderPro.Modules.Ordering.Infrastructure.Orders.Configurations;

internal sealed class OrderLineConfiguration : IEntityTypeConfiguration<OrderLine>
{
    public void Configure(EntityTypeBuilder<OrderLine> builder)
    {
        builder.ToTable("OrderLines");
        builder.HasKey(x => x.Id);
        builder.Ignore(x => x.TotalPriceMinorUnits);
        builder.Property(x => x.Currency).HasMaxLength(3).IsRequired();
        builder.Property(x => x.PricingSource).HasMaxLength(50).IsRequired();
        builder.Property(x => x.PricingReference).HasMaxLength(160).IsRequired();
        builder.Property(x => x.ProductNameSnapshot).HasMaxLength(300).IsRequired();
        builder.Property(x => x.ProductSkuSnapshot).HasMaxLength(100).IsRequired();
        builder.Property(x => x.UnitSnapshot).HasMaxLength(50).IsRequired();
        builder.Property(x => x.VendorNameSnapshot).HasMaxLength(300).IsRequired();
        builder.Property(x => x.TaxPercent).HasPrecision(5, 2);
    }
}
