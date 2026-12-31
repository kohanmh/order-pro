using OrderPro.Modules.Ordering.Application.VendorOrders;
using OrderPro.Modules.Ordering.Application.VendorOrders.Queries.GetVendorOrders;

namespace OrderPro.Modules.Ordering.Application.VendorOrders.Queries.Persistence;

internal partial interface IVendorOrdersQueryRepository
{
    Task<(int totalCount, IReadOnlyList<GetVendorOrdersQueryHandler.Row> rows)> GetVendorOrdersAsync(GetVendorOrdersQuery request, string? status, string? search, bool hasBranchMatch, Guid[] matchedBranchIds, bool hasStatusMatch, string[] matchedStatuses, int page, int pageSize, CancellationToken cancellationToken);
}
