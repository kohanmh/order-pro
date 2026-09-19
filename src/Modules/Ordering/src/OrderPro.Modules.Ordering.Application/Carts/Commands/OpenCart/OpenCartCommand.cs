using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.Ordering.Application.Carts.Commands.OpenCart;

public sealed record OpenCartCommand(
    Guid ActorUserId,
    string BearerToken,
    Guid CustomerId,
    Guid? StoreId,
    string IdempotencyKey) : ICommand<CartResponse>;
