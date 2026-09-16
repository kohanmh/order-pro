using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.Ordering.Application.Carts.Commands.DecrementCartItem;

public sealed record DecrementCartItemCommand(
    Guid ActorUserId,
    Guid CartId,
    Guid ItemId,
    string IdempotencyKey) : ICommand<CartResponse>;
