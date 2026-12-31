using OrderPro.BuildingBlocks.Infrastructure.Data;
using OrderPro.Modules.Identity.Domain.PushSubscriptions;
using OrderPro.Modules.Identity.Domain.Users.ValueObjects;
using Microsoft.EntityFrameworkCore;
using OrderPro.Modules.Identity.Infrastructure.Database;

namespace OrderPro.Modules.Identity.Infrastructure.PushSubscriptions;

internal sealed class PushSubscriptionCommandRepository(CommandRepositoryContext<IdentityDbContext> session) : GenericCommandRepository<PushSubscription, Guid, IdentityDbContext>(session), IPushSubscriptionCommandRepository
{
    public override Task<PushSubscription?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
        FirstRelatedAsync<PushSubscription>(subscription => subscription.Id == id, cancellationToken);

    public Task<PushSubscription?> GetByEndpointAsync(string endpoint, CancellationToken cancellationToken = default) =>
        FirstRelatedAsync<PushSubscription>(
            subscription => subscription.Endpoint == endpoint,
            cancellationToken);

    public Task<PushSubscription?> GetByUserAndEndpointAsync(Guid userId, string endpoint, CancellationToken cancellationToken = default) =>
        FirstRelatedAsync<PushSubscription>(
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

        return await LoadAsync(subscription => subscription.IsActive && userIds.Contains(subscription.UserId), cancellationToken);
    }

    public async Task<IReadOnlyList<PushSubscription>> GetActivePageAsync(
        Guid afterId,
        int take,
        CancellationToken cancellationToken = default)
    {
        return await LoadOrderedWhereAsync(subscription => subscription.IsActive && subscription.Id.CompareTo(afterId) > 0, subscription => subscription.Id, take, cancellationToken);
    }

}
