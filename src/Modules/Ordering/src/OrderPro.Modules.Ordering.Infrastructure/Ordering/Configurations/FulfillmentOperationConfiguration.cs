using OrderPro.Modules.Ordering.Domain.Orders.FulfillmentOperations;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace OrderPro.Modules.Ordering.Infrastructure.Ordering.Configurations;

internal sealed class FulfillmentOperationConfiguration : IEntityTypeConfiguration<FulfillmentOperation>
{
    public void Configure(EntityTypeBuilder<FulfillmentOperation> builder)
    {
        builder.ToTable("FulfillmentOperations");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.IdempotencyKey).HasMaxLength(160).IsRequired();
        builder.Property(x => x.ResultState).HasMaxLength(32).IsRequired();
        builder.Property(x => x.ResultVersion).HasMaxLength(100).IsRequired();
    }
}
