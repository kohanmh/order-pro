using OrderPro.BuildingBlocks.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using OrderPro.Modules.FieldSales.Domain.SalesRoutes;

namespace OrderPro.Modules.FieldSales.Infrastructure.SalesRoutes.Configurations;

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
