using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.Modules.Ordering.Application.Carts.Queries.GetCart;

namespace OrderPro.Modules.Ordering.Application.Carts.Commands.AddCartItem;

public sealed record AddCartItemCommand(
    Guid ActorUserId,
    string BearerToken,
    Guid CartId,
    Guid ProductId,
    int Quantity,
    string IdempotencyKey) : ICommand<CartResponse>;
