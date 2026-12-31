using Microsoft.EntityFrameworkCore;
using OrderPro.BuildingBlocks.Infrastructure.Data;
using OrderPro.BuildingBlocks.Infrastructure.Messaging.Unified;
using OrderPro.Modules.Notification.Application.Abstractions.Data;
using OrderPro.Modules.Notification.Domain.Deliveries;

namespace OrderPro.Modules.Notification.Infrastructure.Database;

public sealed class NotificationDbContext(DbContextOptions<NotificationDbContext> options)
    : ModuleDbContext(options), IDeliveryLease
{
    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema(Schemas.Notification);
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(NotificationDbContext).Assembly);
        modelBuilder.ConfigureModuleMessaging(Schemas.Notification, useCoveringInboxClaimIndex: true);
    }

    public async Task<IReadOnlyList<Delivery>> ClaimDueAsync(
        int take,
        DateTime now,
        CancellationToken cancellationToken = default)
    {
        List<Guid> ids = [.. (await Database
            .SqlQuery<ClaimedId>(
                $"""
                WITH due AS (
                    SELECT TOP ({take}) d.Id
                    FROM [notification].[Deliveries] AS d
                    WHERE (d.Status = N'Pending' AND (d.NextAttemptAtUtc IS NULL OR d.NextAttemptAtUtc <= {now}))
                       OR (d.Status = N'Sending'
                            AND (d.ClaimedUntilUtc IS NULL OR d.ClaimedUntilUtc < {now}))
                    ORDER BY d.NextAttemptAtUtc, d.Id
                )
                UPDATE target
                SET target.Status = N'Sending',
                    target.AttemptCount = target.AttemptCount + 1,
                    target.AttemptedAtUtc = {now},
                    target.ClaimedUntilUtc = DATEADD(MINUTE, 10, {now})
                OUTPUT INSERTED.Id AS Id
                FROM [notification].[Deliveries] AS target
                INNER JOIN due ON due.Id = target.Id
                WHERE (target.Status = N'Pending'
                    AND (target.NextAttemptAtUtc IS NULL OR target.NextAttemptAtUtc <= {now}))
                   OR (target.Status = N'Sending'
                    AND (target.ClaimedUntilUtc IS NULL OR target.ClaimedUntilUtc < {now}))
                """)
            .ToListAsync(cancellationToken))
            .Select(row => row.Id)];

        if (ids.Count == 0)
        {
            return [];
        }

        return await Set<Delivery>()
            .Where(delivery => ids.Contains(delivery.Id))
            .OrderBy(delivery => delivery.NextAttemptAtUtc)
            .ThenBy(delivery => delivery.Id)
            .ToListAsync(cancellationToken);
    }

    private sealed record ClaimedId(Guid Id);
}