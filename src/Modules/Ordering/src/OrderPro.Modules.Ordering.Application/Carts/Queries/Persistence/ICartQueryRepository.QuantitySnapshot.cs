using OrderPro.Modules.Ordering.Application.Carts.Queries.GetCartQuantitySnapshot;
using OrderPro.Modules.Ordering.PublicApi;

namespace OrderPro.Modules.Ordering.Application.Carts.Queries.Persistence;

internal partial interface ICartQueryRepository
{
    Task<(Guid? CartId, PromotionCartQuantityLine[] Lines)> LoadQuantitySnapshotAsync(GetCartQuantitySnapshotQuery request, CancellationToken cancellationToken);
}
