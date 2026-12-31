using OrderPro.Modules.Ordering.Application.Admin;

namespace OrderPro.Modules.Ordering.Application.Admin.Queries.Persistence;

internal partial interface IAdminQueryRepository
{
    Task<AdminOrderItemResponse?> GetAdminOrderItemAsync(Guid orderItemId, CancellationToken cancellationToken);
}
