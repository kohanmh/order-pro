using OrderPro.Modules.Ordering.Application.Admin;
using OrderPro.Modules.Ordering.Application.Admin.Queries.GetAdminCartItems;

namespace OrderPro.Modules.Ordering.Application.Admin.Queries.Persistence;

internal partial interface IAdminQueryRepository
{
    Task<(int totalCount, IReadOnlyList<AdminCartItemResponse> rows)> GetAdminCartItemsAsync(Guid? cartId, string? search, bool hasProductMatch, Guid[] matchedProductIds, int page, int pageSize, CancellationToken cancellationToken);
}
