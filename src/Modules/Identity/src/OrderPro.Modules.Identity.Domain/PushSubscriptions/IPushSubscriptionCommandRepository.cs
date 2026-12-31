using OrderPro.BuildingBlocks.Domain;
namespace OrderPro.Modules.Identity.Domain.PushSubscriptions;

public interface IPushSubscriptionCommandRepository : IGenericCommandRepository<PushSubscription, Guid>
{
    Task<PushSubscription?> GetByEndpointAsync(string endpoint, CancellationToken cancellationToken = default);
    Task<PushSubscription?> GetByUserAndEndpointAsync(Guid userId, string endpoint, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<PushSubscription>> GetActiveByUserIdsAsync(
        IReadOnlyCollection<Guid> userIds,
        CancellationToken cancellationToken = default);
    Task<IReadOnlyList<PushSubscription>> GetActivePageAsync(
        Guid afterId,
        int take,
        CancellationToken cancellationToken = default);
}
