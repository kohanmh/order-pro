using Microsoft.EntityFrameworkCore;
using OrderPro.Modules.Notification.Domain.Deliveries;
using OrderPro.Modules.Notification.Infrastructure.Database;

namespace OrderPro.Modules.Notification.Infrastructure.Deliveries;

internal sealed class DeliveryRepository(NotificationDbContext context) : IDeliveryRepository
{
    public Task<Delivery?> GetByIdempotencyKeyAsync(string idempotencyKey, CancellationToken cancellationToken = default) =>
        context.Deliveries.FirstOrDefaultAsync(delivery => delivery.IdempotencyKey == idempotencyKey, cancellationToken);

    public async Task<IReadOnlyList<Delivery>> GetDueAsync(
        int take,
        DateTime now,
        CancellationToken cancellationToken = default)
    {
        DateTime stale = now.AddMinutes(-10);
        return await context.Deliveries
            .Where(delivery =>
                delivery.Status == DeliveryStatus.Pending && delivery.NextAttemptAtUtc == null
                || delivery.Status == DeliveryStatus.Pending && delivery.NextAttemptAtUtc <= now
                || delivery.Status == DeliveryStatus.Sending && delivery.AttemptedAtUtc != null && delivery.AttemptedAtUtc < stale)
            .OrderBy(delivery => delivery.NextAttemptAtUtc)
            .ThenBy(delivery => delivery.Id)
            .Take(take)
            .ToListAsync(cancellationToken);
    }

    public void Insert(Delivery delivery) => context.Deliveries.Add(delivery);
}
