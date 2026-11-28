

namespace OrderPro.Modules.Ordering.Application.Orders.Queries.GetOrders;

public sealed record OrderListItemResponse(
    Guid Id,
    string Status,
    DateTime CreatedAtUtc,
    long TotalAmount,
    string Vendor);
