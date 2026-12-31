using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Diagnostics;
using OrderPro.BuildingBlocks.Infrastructure.Data;

using OrderPro.BuildingBlocks.Infrastructure.Messaging.Unified;
using OrderPro.Modules.Ordering.Domain.Orders.OrderStatusHistories;

namespace OrderPro.Modules.Ordering.Infrastructure.Database;

public sealed class OrderingDbContext(DbContextOptions<OrderingDbContext> options) : ModuleDbContext(options)
{
    protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder) =>
        optionsBuilder.AddInterceptors(OrderHistoryStateInterceptor.Instance);

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema(Schemas.Ordering);
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(OrderingDbContext).Assembly);

        modelBuilder.ConfigureModuleMessaging(Schemas.Ordering, useCoveringInboxClaimIndex: true);
    }

}

internal sealed class OrderHistoryStateInterceptor : SaveChangesInterceptor
{
    public static readonly OrderHistoryStateInterceptor Instance = new();

    public override InterceptionResult<int> SavingChanges(DbContextEventData eventData, InterceptionResult<int> result)
    {
        MarkNewStatusHistoryAsAdded(eventData.Context);
        return result;
    }

    public override ValueTask<InterceptionResult<int>> SavingChangesAsync(DbContextEventData eventData,
        InterceptionResult<int> result, CancellationToken cancellationToken = default)
    {
        MarkNewStatusHistoryAsAdded(eventData.Context);
        return ValueTask.FromResult(result);
    }

    private static void MarkNewStatusHistoryAsAdded(DbContext? context)
    {
        if (context is null)
        {
            return;
        }

        foreach (EntityEntry<OrderStatusHistory> entry in context.ChangeTracker.Entries<OrderStatusHistory>())
        {
            if (entry.State == EntityState.Modified)
            {
                entry.State = EntityState.Added;
            }
        }
    }
}
