using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.Modules.Ordering.Application.Carts;
using OrderPro.Modules.Ordering.Application.Carts.Commands.AddProductsToCart;

namespace OrderPro.Modules.Ordering.Application.Orders.Commands.ReorderOrder;

public sealed record ReorderOrderCommand(
    Guid ActorUserId,
    string BearerToken,
    Guid OrderId,
    Guid StoreId,
    string IdempotencyKey,
    Guid PricingUserId = default,
    bool IsVisitorSession = false) : ICommand<ReorderResultResponse>;
