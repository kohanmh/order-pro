using Microsoft.EntityFrameworkCore;
using OrderPro.BuildingBlocks.Infrastructure.Data;
using OrderPro.BuildingBlocks.Infrastructure.Messaging.Unified;

namespace OrderPro.Modules.DataImport.Infrastructure.Database;

public sealed class DataImportDbContext(DbContextOptions<DataImportDbContext> options) : ModuleDbContext(options)
{
    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema(Schemas.DataImport);
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(DataImportDbContext).Assembly);
        modelBuilder.ConfigureModuleMessaging(Schemas.DataImport, useCoveringInboxClaimIndex: true);
    }
}
