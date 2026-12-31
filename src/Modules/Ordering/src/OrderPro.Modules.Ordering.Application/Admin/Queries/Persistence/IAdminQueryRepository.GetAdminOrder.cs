using OrderPro.Modules.Ordering.Application.Admin;
using OrderPro.Modules.Ordering.Application.Admin.Queries.Orders.GetAdminOrder;


namespace OrderPro.Modules.Ordering.Application.Admin.Queries.Persistence;

internal partial interface IAdminQueryRepository
{
    Task<(GetAdminOrderQueryHandler.OrderRow? order, IReadOnlyList<GetAdminOrderQueryHandler.LineRow> lineRows, IReadOnlyList<GetAdminOrderQueryHandler.StatusHistoryRow> historyRows)> GetAdminOrderAsync(Guid orderId, CancellationToken cancellationToken);
}
