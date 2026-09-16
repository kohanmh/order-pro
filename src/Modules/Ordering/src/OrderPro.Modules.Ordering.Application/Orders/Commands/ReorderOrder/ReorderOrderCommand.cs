using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.Modules.Ordering.Application.Carts;

namespace OrderPro.Modules.Ordering.Application.Orders.Commands.ReorderOrder;

public sealed record ReorderOrderCommand(
    Guid ActorUserId,
    string BearerToken,
    Guid OrderId,
    Guid StoreId,
    string IdempotencyKey) : ICommand<ReorderResultResponse>;
