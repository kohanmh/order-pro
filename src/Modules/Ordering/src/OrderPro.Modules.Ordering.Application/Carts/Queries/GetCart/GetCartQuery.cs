using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.Ordering.Application.Carts.Queries.GetCart;

public sealed record GetCartQuery(Guid ActorUserId, Guid CartId, string BearerToken) : IQuery<CartResponse>;
