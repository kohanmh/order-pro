using Microsoft.EntityFrameworkCore;
using OrderPro.BuildingBlocks.Infrastructure.Data;
using OrderPro.BuildingBlocks.Infrastructure.Messaging.Unified;

namespace OrderPro.Modules.Customers.Infrastructure.Database;

public sealed class CustomersDbContext(
    DbContextOptions<CustomersDbContext> options)
    : ModuleDbContext(options)
{
    protected override void OnModelCreating(ModelBuilder modelBuilder) =>
        ConfigureOwnedModuleModel(modelBuilder, Schemas.Customers,
            useNonConfirmPendingClaimIndex: true, useEventKindActiveClaimIndex: true);

}
