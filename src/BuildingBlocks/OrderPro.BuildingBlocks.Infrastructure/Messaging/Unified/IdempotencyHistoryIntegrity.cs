using Microsoft.EntityFrameworkCore;

namespace OrderPro.BuildingBlocks.Infrastructure.Messaging.Unified;

public static class IdempotencyHistoryIntegrity
{
    public static bool HasDestructiveChanges(DbContext context) =>
        context.ChangeTracker.Entries<IdempotencyRecord>().Any(entry => entry.State == EntityState.Deleted
            || (entry.State == EntityState.Modified && entry.Property(row => row.CompletedAtUtc).OriginalValue is not null));
}
