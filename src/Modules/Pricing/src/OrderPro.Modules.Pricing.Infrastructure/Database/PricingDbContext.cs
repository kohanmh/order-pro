using Microsoft.EntityFrameworkCore;
using OrderPro.BuildingBlocks.Infrastructure.Data;
using OrderPro.BuildingBlocks.Infrastructure.Messaging.Unified;

namespace OrderPro.Modules.Pricing.Infrastructure.Database;

public sealed class PricingDbContext(DbContextOptions<PricingDbContext> options) : ModuleDbContext(options)
{
    protected override void OnModelCreating(ModelBuilder modelBuilder) =>
        ConfigureOwnedModuleModel(modelBuilder, Schemas.Pricing);
}
