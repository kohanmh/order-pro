using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.Modules.Ordering.Application.Orders.Queries.GetOrders;

namespace OrderPro.Modules.Ordering.Application.Orders.Queries.GetOrder;

public sealed record GetOrderQuery(
    Guid ActorUserId,
    Guid? SessionActorUserId,
    Guid OrderId,
    Guid? CustomerId,
    Guid? StoreId,
    bool FilterByCreator,
    string BearerToken) : IQuery<OrderResponse>;
