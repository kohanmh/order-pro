using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.Ordering.Application.Carts.Queries.GetCarts;

public sealed record GetCartsQuery(Guid ActorUserId, Guid StoreId, string BearerToken, string SearchTerm = "")
    : IQuery<IReadOnlyList<CartListItemResponse>>;
