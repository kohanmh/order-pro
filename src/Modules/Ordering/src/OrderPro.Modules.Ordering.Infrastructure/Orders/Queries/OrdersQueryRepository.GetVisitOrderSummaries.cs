using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.Modules.Ordering.Application.Orders;
using OrderPro.Modules.Ordering.Application.Orders.Queries.GetVisitOrderSummaries;

namespace OrderPro.Modules.Ordering.Infrastructure.Orders.Queries;

internal sealed partial class OrdersQueryRepository
{
    public Task<IReadOnlyList<VisitOrderSummaryResponse>> GetVisitOrderSummariesAsync(Guid visitId, Guid? createdByUserId, CancellationToken cancellationToken)
    {
        const string sql = """
            SELECT
                o.Id,
                o.CreatedAtUtc,
                o.TotalMinorUnits,
                o.Currency
            FROM [ordering].Orders AS o
            WHERE o.VisitId = @VisitId
              AND (@CreatedByUserId IS NULL OR o.CreatedByUserId = @CreatedByUserId)
            ORDER BY o.CreatedAtUtc DESC, o.Id DESC;
            """;
        return executor.QueryAsync<VisitOrderSummaryResponse>(QueryConsistency.Strong, "ordering.orders.getvisitordersummaries", sql, new { VisitId = visitId, CreatedByUserId = createdByUserId }, cancellationToken);
    }
}
