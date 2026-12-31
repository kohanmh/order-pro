using OrderPro.Modules.Ordering.Application.Admin;
using OrderPro.Modules.Ordering.Application.Admin.Queries.Orders.GetAdminOrders;

namespace OrderPro.Modules.Ordering.Application.Admin.Queries.Persistence;

internal partial interface IAdminQueryRepository
{
    Task<(int totalCount, IReadOnlyList<GetAdminOrdersQueryHandler.AdminOrderListRow> rows)> GetAdminOrdersAsync(GetAdminOrdersQuery request, string? search, int[] statuses, Guid[] paymentMethodIds, Guid[] deliveryMethodIds, int page, int pageSize, CancellationToken cancellationToken);
}
