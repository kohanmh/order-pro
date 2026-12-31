using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.Modules.Ordering.Application.Admin;
using OrderPro.Modules.Ordering.Application.Admin.Queries.IntelOrderCounts;

namespace OrderPro.Modules.Ordering.Infrastructure.Admin.Queries;

internal sealed partial class AdminQueryRepository
{
    public Task<IReadOnlyList<IntelOrderCountResponse>> GetIntelOrderCountsAsync(DateTime since, Guid[] ids, int[] excludedStatuses, CancellationToken cancellationToken)
    {
        const string sql = """
            SELECT
                o.CustomerId,
                COUNT(*) AS Count
            FROM [ordering].Orders AS o
            WHERE o.CreatedAtUtc >= @Since
              AND o.Status NOT IN @ExcludedStatuses
              AND o.CustomerId IN @CustomerIds
            GROUP BY o.CustomerId;
            """;
        return executor.QueryAsync<IntelOrderCountResponse>(QueryConsistency.Eventual, "ordering.admin.getintelordercounts", sql, new { Since = since, CustomerIds = ids, ExcludedStatuses = excludedStatuses }, cancellationToken);
    }
}
