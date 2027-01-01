using OrderPro.BuildingBlocks.Infrastructure.Messaging.Unified;
using Microsoft.EntityFrameworkCore;
using OrderPro.BuildingBlocks.Infrastructure.Data;

namespace OrderPro.Modules.MarketingIntel.Infrastructure.Database;

public sealed class MarketingIntelDbContext(DbContextOptions<MarketingIntelDbContext> options)
    : ModuleDbContext(options)
{

    protected override void OnModelCreating(ModelBuilder modelBuilder) =>
        ConfigureOwnedModuleModel(modelBuilder, Schemas.MarketingIntel);
}
