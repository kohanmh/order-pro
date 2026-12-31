using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.Modules.Ordering.Application.Orders;
using OrderPro.Modules.Ordering.Application.Orders.Queries.GetTypicalBasket;

namespace OrderPro.Modules.Ordering.Infrastructure.Orders.Queries;

internal sealed partial class OrdersQueryRepository
{
    public Task<IReadOnlyList<GetTypicalBasketQueryHandler.HistoryRow>> GetTypicalBasketAsync(Guid actorUserId, Guid? customerId, Guid? storeId, DateTime? sinceUtc, CancellationToken cancellationToken)
    {
        const string sql = """
            SELECT TOP (10000)
                l.[ProductId],
                l.[Quantity],
                o.[CreatedAtUtc]
            FROM [ordering].Orders AS o
            INNER JOIN [ordering].OrderLines AS l ON l.OrderId = o.Id
            WHERE o.UserId = @ActorUserId
              AND (@CustomerId IS NULL OR o.CustomerId = @CustomerId)
              AND (@StoreId IS NULL OR o.StoreId = @StoreId)
              AND (@SinceUtc IS NULL OR o.CreatedAtUtc >= @SinceUtc)
              AND o.Status NOT IN (0, 8, 9); -- exclude Draft, Cancelled, Rejected
            """;
        return executor.QueryAsync<GetTypicalBasketQueryHandler.HistoryRow>(QueryConsistency.Strong, "ordering.orders.gettypicalbasket", sql, new { ActorUserId = actorUserId, CustomerId = customerId, StoreId = storeId, SinceUtc = sinceUtc }, cancellationToken);
    }
}
