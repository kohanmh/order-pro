using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using OrderPro.BuildingBlocks.Infrastructure.Data;
using OrderPro.BuildingBlocks.Infrastructure.Messaging.Unified;
using OrderPro.Modules.Engagement.Domain.DiscountUsages;
using OrderPro.Modules.Engagement.Domain.DiscountUsages.OrderItemDiscounts;

namespace OrderPro.Modules.Engagement.Infrastructure.Database;

public sealed class EngagementDbContext(DbContextOptions<EngagementDbContext> options) : ModuleDbContext(options)
{
    protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder) =>
        optionsBuilder.AddInterceptors(ImmutableDiscountLedgerInterceptor.Instance);

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema(Schemas.Engagement);
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(EngagementDbContext).Assembly);

        modelBuilder.ConfigureModuleMessaging(Schemas.Engagement, useCoveringInboxClaimIndex: true);
    }

}

internal sealed class ImmutableDiscountLedgerInterceptor : SaveChangesInterceptor
{
    public static readonly ImmutableDiscountLedgerInterceptor Instance = new();

    public override InterceptionResult<int> SavingChanges(DbContextEventData eventData, InterceptionResult<int> result)
    {
        EnsureImmutableLedgers(eventData.Context);
        return result;
    }

    public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
        DbContextEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
    {
        EnsureImmutableLedgers(eventData.Context);
        return ValueTask.FromResult(result);
    }

    private static void EnsureImmutableLedgers(DbContext? context)
    {
        if (context is not null &&
            (context.ChangeTracker.Entries<DiscountUsage>().Any(x => x.State is EntityState.Modified or EntityState.Deleted)
                || context.ChangeTracker.Entries<OrderItemDiscount>().Any(x => x.State is EntityState.Modified or EntityState.Deleted)))
        {
            throw new InvalidOperationException("Discount attribution ledgers are append-only.");
        }
    }
}
