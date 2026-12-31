using OrderPro.Modules.Ordering.Application.Orders.Queries.GetOrders;
using OrderPro.Modules.Ordering.Application.Admin.Queries.SearchAdminOrders;

namespace OrderPro.Modules.Ordering.Application.Orders.Queries.Persistence;

internal partial interface IOrdersQueryRepository
{
    Task<IReadOnlyList<GetOrdersQueryHandler.OrderListRow>> GetOrdersPageAsync(GetOrdersQuery request, int[] statuses, string? search, OrderSearchCursor? cursor, int take, CancellationToken cancellationToken);
    Task<IReadOnlyList<GetOrdersQueryHandler.StatusCountRow>> GetOrderStatusCountsAsync(GetOrdersQuery request, string? search, CancellationToken cancellationToken);
}
