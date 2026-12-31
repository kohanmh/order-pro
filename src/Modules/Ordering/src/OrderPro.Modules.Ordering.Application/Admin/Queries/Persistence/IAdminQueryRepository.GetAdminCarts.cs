using OrderPro.Modules.Ordering.Application.Admin;
using OrderPro.Modules.Ordering.Application.Admin.Queries.GetAdminCarts;

namespace OrderPro.Modules.Ordering.Application.Admin.Queries.Persistence;

internal partial interface IAdminQueryRepository
{
    Task<(int totalCount, IReadOnlyList<GetAdminCartsQueryHandler.CartListRow> rows)> GetAdminCartsAsync(Guid? customerId, bool occupiedOnly, bool emptyOnly, string? search, bool hasUserMatch, bool hasCustomerMatch, bool hasStoreMatch, Guid[] matchedUserIds, Guid[] matchedCustomerIds, Guid[] matchedStoreIds, int page, int pageSize, CancellationToken cancellationToken);
}
