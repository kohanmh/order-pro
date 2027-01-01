using Microsoft.EntityFrameworkCore;
using OrderPro.BuildingBlocks.Infrastructure.Data;
using OrderPro.BuildingBlocks.Infrastructure.Messaging.Unified;
using OrderPro.Modules.SalesAi.Domain;

namespace OrderPro.Modules.SalesAi.Infrastructure.Database;

public sealed class SalesAiDbContext(DbContextOptions<SalesAiDbContext> options) : ModuleDbContext(options)
{

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema(Schemas.SalesAi);
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(SalesAiDbContext).Assembly);
        modelBuilder.ConfigureModuleMessaging(Schemas.SalesAi, useCoveringInboxClaimIndex: true);
    }
}
