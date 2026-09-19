using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.Ordering.Application.Carts.Queries.GetCartCount;

public sealed record GetCartCountQuery(Guid ActorUserId, Guid CartId) : IQuery<CartCountResponse>;
