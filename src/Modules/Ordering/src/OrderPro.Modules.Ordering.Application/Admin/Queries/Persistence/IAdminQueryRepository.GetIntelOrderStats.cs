using OrderPro.Modules.Ordering.Application.Admin;
using OrderPro.Modules.Ordering.Application.Admin.Queries.IntelOrderStats;

namespace OrderPro.Modules.Ordering.Application.Admin.Queries.Persistence;

internal partial interface IAdminQueryRepository
{
    Task<IReadOnlyList<IntelOrderStatResponse>> GetIntelOrderStatsAsync(DateTime since, int[] excludedStatuses, CancellationToken cancellationToken);
}
