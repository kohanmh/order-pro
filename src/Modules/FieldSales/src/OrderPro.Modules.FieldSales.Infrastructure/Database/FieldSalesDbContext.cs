using Microsoft.EntityFrameworkCore;
using OrderPro.BuildingBlocks.Infrastructure.Outbox;
using OrderPro.Modules.FieldSales.Application.Abstractions.Data;
using OrderPro.Modules.FieldSales.Domain.SalesLines;
using OrderPro.Modules.FieldSales.Domain.SalesRoutes;
using OrderPro.Modules.FieldSales.Domain.Verification;
using OrderPro.Modules.FieldSales.Domain.Visitors;

namespace OrderPro.Modules.FieldSales.Infrastructure.Database;

public sealed class FieldSalesDbContext(DbContextOptions<FieldSalesDbContext> options) : DbContext(options), IUnitOfWork
{
    internal DbSet<SalesRoute> SalesRoutes { get; set; }
    internal DbSet<RouteVisit> RouteVisits { get; set; }
    internal DbSet<AssistedOrder> AssistedOrders { get; set; }
    internal DbSet<VisitVerificationPolicy> VisitVerificationPolicies { get; set; }
    internal DbSet<SalesLine> SalesLines { get; set; }
    internal DbSet<SalesLineProduct> SalesLineProducts { get; set; }
    internal DbSet<VisitorProfile> VisitorProfiles { get; set; }
    internal DbSet<RouteStore> RouteStores { get; set; }
    internal DbSet<RouteSchedule> RouteSchedules { get; set; }
    internal DbSet<ScheduleException> ScheduleExceptions { get; set; }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema(Schemas.FieldSales);
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(FieldSalesDbContext).Assembly);
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(OutboxMessageConfiguration).Assembly);
    }
}
