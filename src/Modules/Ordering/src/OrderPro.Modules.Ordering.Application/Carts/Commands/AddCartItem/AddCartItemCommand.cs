using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.Ordering.Application.Carts.Commands.AddCartItem;

public sealed record AddCartItemCommand(
    Guid ActorUserId,
    string BearerToken,
    Guid CartId,
    Guid VendorProductId,
    int Quantity,
    string IdempotencyKey) : ICommand<CartResponse>;
