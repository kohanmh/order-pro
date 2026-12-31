using OrderPro.BuildingBlocks.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using OrderPro.Modules.FieldSales.Domain.SalesRoutes;

namespace OrderPro.Modules.FieldSales.Infrastructure.SalesRoutes.Configurations;

internal sealed class RouteVisitConfiguration : IEntityTypeConfiguration<RouteVisit>
{
    public void Configure(EntityTypeBuilder<RouteVisit> builder)
    {
        builder.ToTable("RouteVisits");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Status).HasMaxLength(12).IsRequired();
        builder.Property(x => x.Outcome).HasMaxLength(16).IsRequired();
        builder.Property(x => x.OutcomeNote).HasMaxLength(300).IsRequired();
        builder.Property(x => x.ClientOperationId).HasMaxLength(IdempotencyKey.MaxLength).IsRequired();
        builder.Property(x => x.Verification).HasMaxLength(14).IsRequired();
        builder.Property(x => x.VerificationStrength).HasMaxLength(12).IsRequired();
        builder.Property(x => x.ScannedNfcTagUid).HasMaxLength(64).IsRequired();
        builder.Property(x => x.ScannedQrCode).HasMaxLength(64).IsRequired();
        builder.Property(x => x.CheckInLatitude).HasPrecision(9, 6);
        builder.Property(x => x.CheckInLongitude).HasPrecision(9, 6);
        builder.Property(x => x.VerificationDetail).HasColumnType("nvarchar(max)").IsRequired();
        builder.HasIndex(x => x.ClientOperationId).IsUnique();
        builder.HasIndex(x => new { x.VisitorId, x.StoreId, x.VisitDate }).IsUnique();
        builder.HasIndex(x => new { x.VisitorId, x.UpdatedAtUtc, x.Id });
        builder.HasIndex(x => new { x.VisitorId, x.VisitDate, x.Sequence });
        builder.HasIndex(x => new { x.Status, x.VisitDate });
    }
}
