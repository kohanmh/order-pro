using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.Modules.Ordering.Application.Admin;
using OrderPro.Modules.Ordering.Application.Admin.Queries.IntelOrderStats;

namespace OrderPro.Modules.Ordering.Infrastructure.Admin.Queries;

internal sealed partial class AdminQueryRepository
{
    public Task<IReadOnlyList<IntelOrderStatResponse>> GetIntelOrderStatsAsync(DateTime since, int[] excludedStatuses, CancellationToken cancellationToken)
    {
        const string sql = """
            SELECT
                o.CustomerId,
                o.UserId,
                COUNT(*) AS Frequency,
                SUM(o.TotalMinorUnits) AS MonetaryMinorUnits,
                MAX(o.CreatedAtUtc) AS LastOrderAtUtc
            FROM [ordering].Orders AS o
            WHERE o.CreatedAtUtc >= @Since
              AND o.Status NOT IN @ExcludedStatuses
              AND o.CustomerId IS NOT NULL
            GROUP BY o.CustomerId, o.UserId;
            """;
        return executor.QueryAsync<IntelOrderStatResponse>(QueryConsistency.Eventual, "ordering.admin.getintelorderstats", sql, new { Since = since, ExcludedStatuses = excludedStatuses }, cancellationToken);
    }
}
