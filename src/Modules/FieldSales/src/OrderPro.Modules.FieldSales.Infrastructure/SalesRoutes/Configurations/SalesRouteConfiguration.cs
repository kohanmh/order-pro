using OrderPro.BuildingBlocks.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using OrderPro.Modules.FieldSales.Domain.SalesRoutes;

namespace OrderPro.Modules.FieldSales.Infrastructure.SalesRoutes.Configurations;

internal sealed class SalesRouteConfiguration : IEntityTypeConfiguration<SalesRoute>
{
    public void Configure(EntityTypeBuilder<SalesRoute> builder)
    {
        builder.ToTable("SalesRoutes");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Name).HasMaxLength(120).IsRequired();
        builder.Property(x => x.Code).HasMaxLength(32).IsRequired();
        builder.Property(x => x.RowVersion).IsRowVersion();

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
