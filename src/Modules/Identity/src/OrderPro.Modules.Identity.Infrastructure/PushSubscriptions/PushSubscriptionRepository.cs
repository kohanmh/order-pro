using OrderPro.Modules.Identity.Domain.PushSubscriptions;
using OrderPro.Modules.Identity.Domain.Users.ValueObjects;
using Microsoft.EntityFrameworkCore;
using OrderPro.Modules.Identity.Infrastructure.Database;

namespace OrderPro.Modules.Identity.Infrastructure.PushSubscriptions;

internal sealed class PushSubscriptionRepository(IdentityDbContext context) : IPushSubscriptionRepository
{
    public Task<PushSubscription?> GetAsync(Guid id, CancellationToken cancellationToken = default) =>
        context.PushSubscriptions.FirstOrDefaultAsync(subscription => subscription.Id == id, cancellationToken);

    public Task<PushSubscription?> GetByEndpointAsync(string endpoint, CancellationToken cancellationToken = default) =>
        context.PushSubscriptions.FirstOrDefaultAsync(
            subscription => subscription.Endpoint == endpoint,
            cancellationToken);

    public Task<PushSubscription?> GetByUserAndEndpointAsync(Guid userId, string endpoint, CancellationToken cancellationToken = default) =>
        context.PushSubscriptions.FirstOrDefaultAsync(
            subscription => subscription.UserId == userId && subscription.Endpoint == endpoint,
            cancellationToken);

    public async Task<IReadOnlyList<PushSubscription>> GetActiveByUserIdsAsync(
        IReadOnlyCollection<Guid> userIds,
        CancellationToken cancellationToken = default)
    {
        if (userIds.Count == 0)
        {
            return [];
        }

        return await context.PushSubscriptions
            .Where(subscription => subscription.IsActive && userIds.Contains(subscription.UserId))
            .ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<PushSubscription>> GetActivePageAsync(
        Guid afterId,
        int take,
        CancellationToken cancellationToken = default)
    {
        return await context.PushSubscriptions
            .Where(subscription => subscription.IsActive && subscription.Id.CompareTo(afterId) > 0)
            .OrderBy(subscription => subscription.Id)
            .Take(take)
            .ToListAsync(cancellationToken);
    }

    public void Insert(PushSubscription subscription) => context.PushSubscriptions.Add(subscription);
}
