using OrderPro.Modules.Ordering.Application.Admin;
using OrderPro.Modules.Ordering.Application.Admin.Queries.IntelOrderCounts;

namespace OrderPro.Modules.Ordering.Application.Admin.Queries.Persistence;

internal partial interface IAdminQueryRepository
{
    Task<IReadOnlyList<IntelOrderCountResponse>> GetIntelOrderCountsAsync(DateTime since, Guid[] ids, int[] excludedStatuses, CancellationToken cancellationToken);
}
