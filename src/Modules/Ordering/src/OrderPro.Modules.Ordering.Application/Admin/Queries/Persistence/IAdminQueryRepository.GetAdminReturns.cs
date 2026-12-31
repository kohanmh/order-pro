using OrderPro.Modules.Ordering.Application.Admin;
using OrderPro.Modules.Ordering.Application.Admin.Queries.GetAdminReturns;

namespace OrderPro.Modules.Ordering.Application.Admin.Queries.Persistence;

internal partial interface IAdminQueryRepository
{
    Task<IReadOnlyList<AdminReturnListItemResponse>> GetAdminReturnsAsync(int limit, Guid? orderId, string? status, string? search, bool hasCustomerMatch, Guid[] matchedCustomerIds, bool hasStatusMatch, string[] matchedStatuses, CancellationToken cancellationToken);
}
