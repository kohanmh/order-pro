using OrderPro.BuildingBlocks.Application.Composition;
using MediatR;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Ordering.Application.Carts.Queries.GetCartQuantitySnapshot;
using OrderPro.Modules.Ordering.Application.Carts.Queries.GetPromotionCart;
using OrderPro.Modules.Ordering.PublicApi;

namespace OrderPro.Modules.Ordering.Application.PublicApi;

/// <summary>
/// Request-scoped promotion cart API. GetLatest is memoized so a single HTTP
/// request (batch status, or accidental double load) builds the snapshot once.
/// </summary>
[ModulePublicApi(typeof(IOrderingPromotionCartApi))]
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
        Guid pricingUserId = default,
        bool isVisitorSession = false,
        CancellationToken cancellationToken = default) =>
        sender.Send(new GetPromotionCartQuery(
            actorUserId, customerId, storeId, cartId, cartRowVersion,
            bearerToken,
            PricingUserId: PricingUser(actorUserId, pricingUserId, isVisitorSession),
            IsVisitorSession: isVisitorSession), cancellationToken);

    public Task<Result<PromotionCartSnapshot>> GetLatestAsync(
        Guid actorUserId,
        Guid customerId,
        Guid storeId,
        Guid cartId,
        string bearerToken,
        Guid pricingUserId = default,
        bool isVisitorSession = false,
        CancellationToken cancellationToken = default)
    {
        var key = new LatestKey(
            actorUserId, customerId, storeId, cartId, bearerToken, pricingUserId, isVisitorSession);
        if (_latest.TryGetValue(key, out Task<Result<PromotionCartSnapshot>>? existing))
        {
            return existing;
        }

        Task<Result<PromotionCartSnapshot>> load = sender.Send(new GetPromotionCartQuery(
            actorUserId, customerId, storeId, cartId, string.Empty,
            bearerToken,
            IgnoreCartRowVersion: true,
            AllowPriceMetadataDrift: true,
            AllowIncompletePricing: true,
            PricingUserId: PricingUser(actorUserId, pricingUserId, isVisitorSession),
            IsVisitorSession: isVisitorSession), cancellationToken);
        _latest[key] = load;
        return load;
    }

    public Task<Result<PromotionCartQuantitySnapshot>> GetQuantitySnapshotAsync(
        Guid actorUserId,
        Guid customerId,
        Guid storeId,
        Guid? cartId,
        CancellationToken cancellationToken = default) =>
        sender.Send(
            new GetCartQuantitySnapshotQuery(actorUserId, customerId, storeId, cartId),
            cancellationToken);

    private static Guid PricingUser(Guid actorUserId, Guid pricingUserId, bool isVisitorSession) =>
        isVisitorSession || pricingUserId != Guid.Empty ? pricingUserId : actorUserId;

    private readonly record struct LatestKey(
        Guid ActorUserId,
        Guid CustomerId,
        Guid StoreId,
        Guid CartId,
        string BearerToken,
        Guid PricingUserId,
        bool IsVisitorSession);
}
