using Microsoft.EntityFrameworkCore;
using OrderPro.Modules.Notification.Domain.Deliveries;
using OrderPro.Modules.Notification.Infrastructure.Database;

namespace OrderPro.Modules.Notification.Infrastructure.Deliveries;

internal sealed class DeliveryRepository(NotificationDbContext context) : IDeliveryRepository
{
    public Task<Delivery?> GetByIdempotencyKeyAsync(string idempotencyKey, CancellationToken cancellationToken = default) =>
        context.Deliveries.FirstOrDefaultAsync(delivery => delivery.IdempotencyKey == idempotencyKey, cancellationToken);

    public async Task<IReadOnlyList<Delivery>> ClaimDueAsync(
        int take,
        DateTime now,
        CancellationToken cancellationToken = default)
    {
        List<Guid> ids = [.. (await context.Database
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

        return await context.Deliveries
            .Where(delivery => ids.Contains(delivery.Id))
            .OrderBy(delivery => delivery.NextAttemptAtUtc)
            .ThenBy(delivery => delivery.Id)
            .ToListAsync(cancellationToken);
    }

    public void Insert(Delivery delivery) => context.Deliveries.Add(delivery);

    private sealed class ClaimedId
    {
        public Guid Id { get; set; } = Guid.Empty;
    }
}
