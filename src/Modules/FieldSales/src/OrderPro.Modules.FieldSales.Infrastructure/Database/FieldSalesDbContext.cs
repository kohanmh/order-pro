using Microsoft.EntityFrameworkCore;
using OrderPro.Modules.FieldSales.Application.Abstractions.Data;
using OrderPro.Modules.FieldSales.Domain.SalesRoutes;

namespace OrderPro.Modules.FieldSales.Infrastructure.Database;

public sealed class FieldSalesDbContext(DbContextOptions<FieldSalesDbContext> options) : DbContext(options), IUnitOfWork
{
    internal DbSet<SalesRoute> SalesRoutes { get; set; }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema(Schemas.FieldSales);
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(FieldSalesDbContext).Assembly);
    }
}
