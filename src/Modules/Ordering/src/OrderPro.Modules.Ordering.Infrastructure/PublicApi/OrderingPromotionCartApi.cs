using MediatR;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Ordering.Application.Carts.Queries.GetPromotionCart;
using OrderPro.Modules.Ordering.PublicApi;

namespace OrderPro.Modules.Ordering.Infrastructure.PublicApi;

internal sealed class OrderingPromotionCartApi(ISender sender) : IOrderingPromotionCartApi
{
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
        CancellationToken cancellationToken = default) =>
        sender.Send(new GetPromotionCartQuery(
            actorUserId, customerId, storeId, cartId, string.Empty,
            bearerToken,
            IgnoreCartRowVersion: true,
            AllowPriceMetadataDrift: true,
            AllowIncompletePricing: true), cancellationToken);
}
