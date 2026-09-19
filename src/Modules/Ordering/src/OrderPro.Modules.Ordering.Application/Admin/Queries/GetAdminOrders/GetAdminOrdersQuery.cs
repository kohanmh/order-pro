using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.Modules.Ordering.Application.Admin;

namespace OrderPro.Modules.Ordering.Application.Admin.Queries.GetAdminOrders;

public sealed record GetAdminOrdersQuery(string? Status, Guid? CustomerId, int? Limit)
    : IQuery<IReadOnlyList<AdminOrderListItemResponse>>;
