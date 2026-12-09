using OrderPro.Modules.Ordering.Domain.RouteSettlements.RouteSettlementLines;
using OrderPro.Modules.Ordering.Domain.Shipments.ShipmentItems;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace OrderPro.Modules.Ordering.Infrastructure.Settlements.Configurations;

internal sealed class RouteSettlementLineConfiguration : IEntityTypeConfiguration<RouteSettlementLine>
{
    public void Configure(EntityTypeBuilder<RouteSettlementLine> builder)
    {
        builder.ToTable("RouteSettlementLines");
        builder.HasKey(x => x.Id);

        builder.HasOne(x => x.Route)
            .WithMany()
            .HasForeignKey(x => x.RouteId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(x => x.ShipmentItem)
            .WithMany()
            .HasForeignKey(x => x.ShipmentItemId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
