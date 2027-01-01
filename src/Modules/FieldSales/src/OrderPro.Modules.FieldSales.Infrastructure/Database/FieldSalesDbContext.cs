using Microsoft.EntityFrameworkCore;
using OrderPro.BuildingBlocks.Infrastructure.Data;
using OrderPro.BuildingBlocks.Infrastructure.Messaging.Unified;

namespace OrderPro.Modules.FieldSales.Infrastructure.Database;

public sealed class FieldSalesDbContext(DbContextOptions<FieldSalesDbContext> options) : ModuleDbContext(options)
{
    protected override void OnModelCreating(ModelBuilder modelBuilder) =>
        ConfigureOwnedModuleModel(modelBuilder, Schemas.FieldSales);
}
