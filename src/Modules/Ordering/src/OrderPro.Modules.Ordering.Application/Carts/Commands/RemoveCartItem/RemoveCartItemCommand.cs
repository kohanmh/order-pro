using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.Modules.Ordering.Application.Carts.Queries.GetCart;

namespace OrderPro.Modules.Ordering.Application.Carts.Commands.RemoveCartItem;

public sealed record RemoveCartItemCommand(
    Guid ActorUserId,
    string BearerToken,
    Guid CartId,
    Guid ItemId,
    string IdempotencyKey) : ICommand<CartResponse>;
