using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Infrastructure.Data.Queries;
using OrderPro.Modules.Ordering.Application.Dashboard.Queries.Persistence;
using StatusCountRow = OrderPro.Modules.Ordering.Application.Dashboard.Queries.GetOrderActionQueue.GetOrderActionQueueQueryHandler.StatusCountRow;
using AttentionRow = OrderPro.Modules.Ordering.Application.Dashboard.Queries.GetOrderActionQueue.GetOrderActionQueueQueryHandler.AttentionRow;

namespace OrderPro.Modules.Ordering.Infrastructure.Dashboard.Queries;

internal sealed class DashboardQueryRepository(IDapperQueryExecutor<OrderingQueryModule> executor) : IDashboardQueryRepository
{
    public Task<IReadOnlyList<StatusCountRow>> OpenCountsAsync(int[] openStatuses, CancellationToken cancellationToken)
    {
        const string sql = """
            SELECT
                o.Status,
                COUNT(*) AS Count,
                ISNULL(SUM(o.TotalMinorUnits), 0) AS TotalMinorUnits
            FROM [ordering].Orders AS o
            WHERE o.Status IN @OpenStatuses
            GROUP BY o.Status;
            """;
        return executor.QueryAsync<StatusCountRow>(QueryConsistency.Strong, "ordering.dashboard.open-counts", sql, new { OpenStatuses = openStatuses }, cancellationToken);
    }
    public Task<int> CancelledCountAsync(DateTime fromUtc, DateTime toUtc, int cancelled, CancellationToken cancellationToken)
    {
        const string sql = """
            SELECT COUNT(*)
            FROM [ordering].Orders AS o
            WHERE o.Status = @Cancelled
              AND o.CreatedAtUtc >= @FromUtc
              AND o.CreatedAtUtc < @ToUtc;
            """;
        return executor.ExecuteScalarAsync<int>(QueryConsistency.Strong, "ordering.dashboard.cancelled-count", sql, new { FromUtc = fromUtc, ToUtc = toUtc, Cancelled = cancelled }, cancellationToken);
    }
    public Task<IReadOnlyList<AttentionRow>> AttentionAsync(int pending, int take, CancellationToken cancellationToken)
    {
        const string sql = """
            SELECT
                o.Id,
                o.CustomerNameSnapshot AS Customer,
                o.StoreNameSnapshot AS Store,
                o.Status,
                o.TotalMinorUnits,
                o.Currency,
                o.CreatedAtUtc
            FROM [ordering].Orders AS o
            WHERE o.Status = @Pending
            ORDER BY o.CreatedAtUtc ASC, o.Id ASC
            OFFSET 0 ROWS
            FETCH NEXT @Take ROWS ONLY;
            """;
        return executor.QueryAsync<AttentionRow>(QueryConsistency.Strong, "ordering.dashboard.attention", sql, new { Pending = pending, Take = take }, cancellationToken);
    }
}
