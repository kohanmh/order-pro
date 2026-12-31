using Microsoft.EntityFrameworkCore;
using OrderPro.BuildingBlocks.Infrastructure.Data;

namespace OrderPro.BuildingBlocks.Infrastructure.Messaging.Unified;

/// <summary>Compatibility operations for an explicitly authorized historical resource-receipt lifecycle.</summary>
public static class LegacyResourceReceiptLifecycle
{
    // Certain historical physical deletions permit reuse of a deleted resource's keys.
    // This never removes another operation scope, incomplete reservation, or shared
    // messaging history. The caller must own the transaction that deletes the resource.
    public static async Task RetireCompletedAsync<TDbContext>(TDbContext context, EfUnitOfWork<TDbContext> owner,
        string operation, string scope, Guid resourceId, CancellationToken cancellationToken)
        where TDbContext : DbContext
    {
        EnsureOwner(context, owner);
        ArgumentException.ThrowIfNullOrWhiteSpace(operation);
        ArgumentException.ThrowIfNullOrWhiteSpace(scope);
        if (resourceId == Guid.Empty)
        {
            throw new ArgumentException("Receipt retirement requires a real resource.", nameof(resourceId));
        }

        await context.Set<IdempotencyRecord>()
            .Where(row => row.OperationName == operation && row.ScopeKey == scope
                && row.ResourceId == resourceId && row.CompletedAtUtc != null)
            .ExecuteDeleteAsync(cancellationToken);
    }

    // Multi-phase aggregate replacement must keep the generic SQL reservation
    // attached until the executor completes it in the owner transaction.
    public static void DetachBusinessGraphPreservingReceipts<TDbContext>(TDbContext context, EfUnitOfWork<TDbContext> owner)
        where TDbContext : DbContext
    {
        EnsureOwner(context, owner);
        foreach (Microsoft.EntityFrameworkCore.ChangeTracking.EntityEntry entry in
            context.ChangeTracker.Entries().Where(entry => entry.Entity is not IdempotencyRecord).ToArray())
        {
            entry.State = EntityState.Detached;
        }
    }

    private static void EnsureOwner<TDbContext>(TDbContext context, EfUnitOfWork<TDbContext> owner) where TDbContext : DbContext
    {
        if (!owner.Owns(context) || context.Database.CurrentTransaction is null)
        {
            throw new InvalidOperationException("The resource receipt lifecycle requires its owning transaction.");
        }
    }
}
