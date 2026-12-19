using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.Modules.Ordering.PublicApi;

namespace OrderPro.Modules.Ordering.Application.Carts.Queries.GetCartQuantitySnapshot;

public sealed record GetCartQuantitySnapshotQuery(
    Guid ActorUserId,
    Guid CustomerId,
    Guid StoreId,
    Guid? CartId) : IQuery<PromotionCartQuantitySnapshot>;
