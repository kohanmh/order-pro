using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using OrderPro.Modules.Ordering.Domain.Orders;

namespace OrderPro.Modules.Ordering.Infrastructure.Ordering.Configurations;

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
        builder.HasIndex(x => new { x.OrderId, x.Id }).IsUnique();
        builder.HasIndex(x => x.PriceId);
        builder.HasIndex(x => new { x.OrderId, x.VendorBranchId });
    }
}

internal sealed class OrderStatusHistoryConfiguration : IEntityTypeConfiguration<OrderStatusHistory>
{
    public void Configure(EntityTypeBuilder<OrderStatusHistory> builder)
    {
        builder.ToTable("OrderStatusHistory");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).ValueGeneratedNever();
        builder.Property(x => x.FromStatus).HasMaxLength(32).IsRequired();
        builder.Property(x => x.ToStatus).HasMaxLength(32).IsRequired();
        builder.Property(x => x.IdempotencyKey).HasMaxLength(160).IsRequired();
        builder.HasIndex(x => new { x.OrderId, x.OccurredAtUtc });
        builder.HasIndex(x => x.IdempotencyKey).IsUnique();
    }
}

internal sealed class FulfillmentOperationConfiguration : IEntityTypeConfiguration<FulfillmentOperation>
{
    public void Configure(EntityTypeBuilder<FulfillmentOperation> builder)
    {
        builder.ToTable("FulfillmentOperations");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.IdempotencyKey).HasMaxLength(160).IsRequired();
        builder.Property(x => x.ResultState).HasMaxLength(32).IsRequired();
        builder.Property(x => x.ResultVersion).HasMaxLength(100).IsRequired();
        builder.HasIndex(x => x.IdempotencyKey).IsUnique();
    }
}
