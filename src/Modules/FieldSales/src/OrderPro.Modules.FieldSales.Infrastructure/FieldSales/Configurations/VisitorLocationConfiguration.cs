using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using OrderPro.Modules.FieldSales.Domain.Visitors;

namespace OrderPro.Modules.FieldSales.Infrastructure.FieldSales.Configurations;

internal sealed class VisitorLocationConfiguration : IEntityTypeConfiguration<VisitorLocation>
{
    public void Configure(EntityTypeBuilder<VisitorLocation> builder)
    {
        builder.ToTable("VisitorLocations");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Latitude).HasPrecision(9, 6);
        builder.Property(x => x.Longitude).HasPrecision(9, 6);
        builder.Property(x => x.AccuracyMeters).HasPrecision(9, 2);
        builder.Property(x => x.AltitudeMeters).HasPrecision(10, 2);
        builder.Property(x => x.SpeedMetersPerSecond).HasPrecision(7, 2);
        builder.Property(x => x.HeadingDegrees).HasPrecision(6, 2);
        builder.HasIndex(x => new { x.VisitorId, x.CapturedAtUtc });
    }
}
