using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.Ordering.Application.Carts.Commands.ClearCart;

public sealed record ClearCartCommand(
    Guid ActorUserId,
    Guid CartId,
    string IdempotencyKey) : ICommand<CartResponse>;
