using OrderPro.Modules.Ordering.Application.Admin;

namespace OrderPro.Modules.Ordering.Application.Admin.Queries.Persistence;

internal partial interface IAdminQueryRepository
{
    Task<IReadOnlyList<AdminOrderItemResponse>> GetAdminOrderItemsByIdsAsync(Guid[] ids, CancellationToken cancellationToken);
}
