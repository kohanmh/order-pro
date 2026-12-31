using OrderPro.Modules.Ordering.Application.Admin;
using OrderPro.Modules.Ordering.Application.Admin.Queries.SearchAdminOrders;

namespace OrderPro.Modules.Ordering.Application.Admin.Queries.Persistence;

internal partial interface IAdminQueryRepository
{
    Task<IReadOnlyList<SearchAdminOrdersQueryHandler.OrderRow>> SearchAdminOrdersAsync(string? search, int? status, Guid? vendorBranchId, DateTime? createdAtUtc, Guid? id, int take, CancellationToken cancellationToken);
}
