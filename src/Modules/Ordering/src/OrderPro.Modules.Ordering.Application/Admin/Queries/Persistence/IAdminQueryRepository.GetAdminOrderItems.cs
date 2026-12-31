using OrderPro.Modules.Ordering.Application.Admin;

namespace OrderPro.Modules.Ordering.Application.Admin.Queries.Persistence;

internal partial interface IAdminQueryRepository
{
    Task<IReadOnlyList<AdminOrderItemResponse>> GetAdminOrderItemsAsync(Guid? orderId, string? search, CancellationToken cancellationToken);
}
