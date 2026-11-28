using OrderPro.Modules.Ordering.Domain.ProofOfDeliveryDeletionJobs;
using OrderPro.Modules.Ordering.Domain.RouteSettlements.RouteSettlementLines;
using OrderPro.Modules.Ordering.Domain.Shipments.ShipmentItems;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace OrderPro.Modules.Ordering.Infrastructure.Ordering.Configurations;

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

internal sealed class ProofOfDeliveryDeletionJobConfiguration : IEntityTypeConfiguration<ProofOfDeliveryDeletionJob>
{
    public void Configure(EntityTypeBuilder<ProofOfDeliveryDeletionJob> builder)
    {
        builder.ToTable("ProofOfDeliveryDeletionJobs");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.StoredName).HasMaxLength(1000).IsRequired();
        builder.Property(x => x.ProofKind).HasConversion<string>().HasMaxLength(16);
        builder.Property(x => x.RowVersion).IsRowVersion();
        builder.HasIndex(x => x.StoredName).IsUnique().HasFilter("[StoredName] <> ''");
        builder.HasIndex(x => new { x.CompletedAtUtc, x.ProcessingStartedAtUtc, x.CreatedAtUtc });
    }
}
