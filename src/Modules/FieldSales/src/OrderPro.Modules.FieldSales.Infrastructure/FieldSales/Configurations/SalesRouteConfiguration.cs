using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using OrderPro.Modules.FieldSales.Domain.SalesRoutes;

namespace OrderPro.Modules.FieldSales.Infrastructure.FieldSales.Configurations;

internal sealed class SalesRouteConfiguration : IEntityTypeConfiguration<SalesRoute>
{
    public void Configure(EntityTypeBuilder<SalesRoute> builder)
    {
        builder.ToTable("SalesRoutes");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Name).HasMaxLength(120).IsRequired();
        builder.Property(x => x.Code).HasMaxLength(32).IsRequired();
        builder.Property(x => x.RowVersion).IsRowVersion();
        builder.HasIndex(x => x.Code).IsUnique();
        builder.Navigation(x => x.Stores).HasField("_stores");
        builder.Navigation(x => x.Schedules).HasField("_schedules");
        builder.Navigation(x => x.Visits).HasField("_visits");

        builder.HasOne(x => x.SalesLine)
            .WithMany()
            .HasForeignKey(x => x.SalesLineId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(x => x.VerificationPolicy)
            .WithMany()
            .HasForeignKey(x => x.VerificationPolicyId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasMany(x => x.Stores)
            .WithOne(x => x.Route)
            .HasForeignKey(x => x.RouteId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasMany(x => x.Schedules)
            .WithOne(x => x.Route)
            .HasForeignKey(x => x.RouteId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasMany(x => x.Visits)
            .WithOne(x => x.Route)
            .HasForeignKey(x => x.RouteId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class RouteVisitConfiguration : IEntityTypeConfiguration<RouteVisit>
{
    public void Configure(EntityTypeBuilder<RouteVisit> builder)
    {
        builder.ToTable("RouteVisits");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Status).HasMaxLength(12).IsRequired();
        builder.Property(x => x.Outcome).HasMaxLength(16).IsRequired();
        builder.Property(x => x.OutcomeNote).HasMaxLength(300).IsRequired();
        builder.Property(x => x.ClientOperationId).HasMaxLength(160).IsRequired();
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

internal sealed class AssistedOrderConfiguration : IEntityTypeConfiguration<AssistedOrder>
{
    public void Configure(EntityTypeBuilder<AssistedOrder> builder)
    {
        builder.ToTable("AssistedOrders");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.ClientOperationId).HasMaxLength(160).IsRequired();
        builder.Property(x => x.Status).HasMaxLength(20).IsRequired();
        builder.HasIndex(x => x.ClientOperationId).IsUnique();
        builder.HasOne(x => x.Visit)
            .WithMany()
            .HasForeignKey(x => x.VisitId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class RouteStoreConfiguration : IEntityTypeConfiguration<RouteStore>
{
    public void Configure(EntityTypeBuilder<RouteStore> builder)
    {
        builder.ToTable("RouteStores");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.StoreIsActive).HasDefaultValue(true);
        builder.Property(x => x.Latitude).HasPrecision(9, 6);
        builder.Property(x => x.Longitude).HasPrecision(9, 6);
        builder.Property(x => x.NfcTagUid).HasMaxLength(64).IsRequired();
        builder.Property(x => x.QrCode).HasMaxLength(64).IsRequired();
        builder.HasIndex(x => new { x.RouteId, x.StoreId }).IsUnique();
        builder.HasIndex(x => new { x.RouteId, x.Sequence });
    }
}

internal sealed class RouteScheduleConfiguration : IEntityTypeConfiguration<RouteSchedule>
{
    public void Configure(EntityTypeBuilder<RouteSchedule> builder)
    {
        builder.ToTable("RouteSchedules");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.RowVersion)
            .IsRowVersion()
            .ValueGeneratedOnAddOrUpdate();
        builder.HasIndex(x => new { x.RouteId, x.VisitorId, x.Weekday, x.CycleOffset }).IsUnique();
    }
}

internal sealed class ScheduleExceptionConfiguration : IEntityTypeConfiguration<ScheduleException>
{
    public void Configure(EntityTypeBuilder<ScheduleException> builder)
    {
        builder.ToTable("ScheduleExceptions");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Action).HasConversion<string>().HasMaxLength(10);
        builder.Property(x => x.Reason).HasMaxLength(200).IsRequired();
        builder.HasIndex(x => new { x.Date, x.RouteId, x.VisitorId });
    }
}
