using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.Modules.Ordering.Application.Carts.Queries.GetCart;

namespace OrderPro.Modules.Ordering.Application.Carts.Commands.OpenCart;

public sealed record OpenCartCommand(
    Guid ActorUserId,
    string BearerToken,
    Guid CustomerId,
    Guid? StoreId,
    string IdempotencyKey) : ICommand<CartResponse>;
