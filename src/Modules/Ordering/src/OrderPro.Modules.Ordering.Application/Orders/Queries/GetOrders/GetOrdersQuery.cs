using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.Ordering.Application.Orders.Queries.GetOrders;

public sealed record GetOrdersQuery(
    Guid ActorUserId,
    Guid? SessionActorUserId,
    Guid? CustomerId,
    Guid? StoreId,
    string? Search,
    int Limit,
    string? Cursor,
    string? Status) : IQuery<GetOrdersPageResponse>;
