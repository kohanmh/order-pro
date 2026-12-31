using OrderPro.Modules.Ordering.Application.Orders;
using OrderPro.Modules.Ordering.Application.Orders.Queries.GetVisitOrderSummaries;

namespace OrderPro.Modules.Ordering.Application.Orders.Queries.Persistence;

internal partial interface IOrdersQueryRepository
{
    Task<IReadOnlyList<VisitOrderSummaryResponse>> GetVisitOrderSummariesAsync(Guid visitId, Guid? createdByUserId, CancellationToken cancellationToken);
}
