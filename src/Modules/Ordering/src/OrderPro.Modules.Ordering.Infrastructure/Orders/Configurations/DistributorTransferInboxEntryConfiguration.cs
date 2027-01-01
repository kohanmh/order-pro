using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using OrderPro.Modules.Ordering.Domain.Orders;
using OrderPro.Modules.Ordering.Infrastructure.Orders;

namespace OrderPro.Modules.Ordering.Infrastructure.Orders.Configurations;

internal sealed class DistributorTransferInboxEntryConfiguration : IEntityTypeConfiguration<DistributorTransferInboxEntry>
{
    public void Configure(EntityTypeBuilder<DistributorTransferInboxEntry> builder)
    {
        builder.ToTable("DistributorTransferInbox");
        builder.HasKey(x => x.EventId);
    }
}
