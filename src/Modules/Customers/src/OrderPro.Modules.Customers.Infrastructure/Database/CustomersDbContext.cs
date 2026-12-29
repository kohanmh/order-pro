using Microsoft.EntityFrameworkCore;
using OrderPro.BuildingBlocks.Infrastructure.Data;
using OrderPro.BuildingBlocks.Infrastructure.Messaging.Unified;

namespace OrderPro.Modules.Customers.Infrastructure.Database;

public sealed class CustomersDbContext(
    DbContextOptions<CustomersDbContext> options)
    : ModuleDbContext(options)
{
    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema(Schemas.Customers);

        modelBuilder.ApplyConfigurationsFromAssembly(
            typeof(CustomersDbContext).Assembly);

        modelBuilder.ConfigureModuleMessaging(
            Schemas.Customers,
            useCoveringInboxClaimIndex: true,
            useNonConfirmPendingClaimIndex: true,
            useEventKindActiveClaimIndex: true);
    }

}
