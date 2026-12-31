using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.Modules.Ordering.Application.Orders;
using OrderPro.Modules.Ordering.Application.Orders.Queries.GetNeighbourhoodBasket;

namespace OrderPro.Modules.Ordering.Infrastructure.Orders.Queries;

internal sealed partial class OrdersQueryRepository
{
    public Task<IReadOnlyList<GetNeighbourhoodBasketQueryHandler.HistoryRow>> GetNeighbourhoodBasketAsync(IReadOnlyList<Guid> nearbyStores, Guid storeId, DateTime sinceUtc, CancellationToken cancellationToken)
    {
        const string sql = """
            SELECT TOP (10000)
                l.ProductId,
                l.Quantity,
                o.CreatedAtUtc,
                o.StoreId
            FROM [ordering].Orders AS o
            INNER JOIN [ordering].OrderLines AS l ON l.OrderId = o.Id
            WHERE o.StoreId IN @StoreIds
              AND o.StoreId <> @StoreId
              AND o.CreatedAtUtc >= @SinceUtc
              AND o.Status NOT IN (0, 8, 9) -- exclude Draft, Cancelled, Rejected
            ORDER BY o.CreatedAtUtc DESC;
            """;
        return executor.QueryAsync<GetNeighbourhoodBasketQueryHandler.HistoryRow>(QueryConsistency.Eventual, "ordering.orders.getneighbourhoodbasket", sql, new { StoreIds = nearbyStores, StoreId = storeId, SinceUtc = sinceUtc }, cancellationToken);
    }
}
