namespace OrderPro.Modules.Ordering.Application.Orders.Queries.GetOrders;

public sealed record GetOrdersPageResponse(
    IReadOnlyList<OrderResponse> Items,
    string? NextCursor,
    bool HasNextPage);
