using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.Ordering.Application.Carts.Commands.RemoveCartItem;

public sealed record RemoveCartItemCommand(
    Guid ActorUserId,
    Guid CartId,
    Guid ItemId,
    string IdempotencyKey) : ICommand<CartResponse>;
