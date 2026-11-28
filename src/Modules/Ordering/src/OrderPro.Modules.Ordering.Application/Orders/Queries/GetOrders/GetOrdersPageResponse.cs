

namespace OrderPro.Modules.Ordering.Application.Orders.Queries.GetOrders;

public sealed record OrderStatusCountResponse(string Status, int Count);

public sealed record GetOrdersPageResponse(
    IReadOnlyList<OrderListItemResponse> Items,
    string? NextCursor,
    bool HasNextPage,
    IReadOnlyList<OrderStatusCountResponse> StatusCounts);
