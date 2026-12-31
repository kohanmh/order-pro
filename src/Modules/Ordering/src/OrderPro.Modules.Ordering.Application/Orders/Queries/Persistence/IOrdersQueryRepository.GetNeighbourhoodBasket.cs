using OrderPro.Modules.Ordering.Application.Orders;
using OrderPro.Modules.Ordering.Application.Orders.Queries.GetNeighbourhoodBasket;

namespace OrderPro.Modules.Ordering.Application.Orders.Queries.Persistence;

internal partial interface IOrdersQueryRepository
{
    Task<IReadOnlyList<GetNeighbourhoodBasketQueryHandler.HistoryRow>> GetNeighbourhoodBasketAsync(IReadOnlyList<Guid> nearbyStores, Guid storeId, DateTime sinceUtc, CancellationToken cancellationToken);
}
