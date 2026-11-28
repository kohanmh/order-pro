using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.Modules.Ordering.Application.Carts.Queries.GetCart;

namespace OrderPro.Modules.Ordering.Application.Carts.Commands.ClearCart;

public sealed record ClearCartCommand(
    Guid ActorUserId,
    Guid CartId,
    string IdempotencyKey) : ICommand<CartResponse>;
