using MediatR;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Ordering.Application.Carts.Queries.GetPromotionCart;
using OrderPro.Modules.Ordering.PublicApi;

namespace OrderPro.Modules.Ordering.Infrastructure.PublicApi;

/// <summary>
/// Request-scoped promotion cart API. GetLatest is memoized so a single HTTP
/// request (batch status, or accidental double load) builds the snapshot once.
/// </summary>
internal sealed class OrderingPromotionCartApi(ISender sender) : IOrderingPromotionCartApi
{
    private readonly Dictionary<LatestKey, Task<Result<PromotionCartSnapshot>>> _latest = [];

    public Task<Result<PromotionCartSnapshot>> GetAsync(
        Guid actorUserId,
        Guid customerId,
        Guid storeId,
        Guid cartId,
        string cartRowVersion,
        string bearerToken,
        CancellationToken cancellationToken = default) =>
        sender.Send(new GetPromotionCartQuery(
            actorUserId, customerId, storeId, cartId, cartRowVersion,
            bearerToken), cancellationToken);

    public Task<Result<PromotionCartSnapshot>> GetLatestAsync(
        Guid actorUserId,
        Guid customerId,
        Guid storeId,
        Guid cartId,
        string bearerToken,
        CancellationToken cancellationToken = default)
    {
        var key = new LatestKey(actorUserId, customerId, storeId, cartId, bearerToken);
        if (_latest.TryGetValue(key, out Task<Result<PromotionCartSnapshot>>? existing))
        {
            return existing;
        }

        Task<Result<PromotionCartSnapshot>> load = sender.Send(new GetPromotionCartQuery(
            actorUserId, customerId, storeId, cartId, string.Empty,
            bearerToken,
            IgnoreCartRowVersion: true,
            AllowPriceMetadataDrift: true,
            AllowIncompletePricing: true), cancellationToken);
        _latest[key] = load;
        return load;
    }

    private readonly record struct LatestKey(
        Guid ActorUserId,
        Guid CustomerId,
        Guid StoreId,
        Guid CartId,
        string BearerToken);
}
