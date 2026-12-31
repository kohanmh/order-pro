using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Infrastructure.Data.Queries;
using OrderPro.Modules.Ordering.Application.Carts.Queries.GetCartCount;
using OrderPro.Modules.Ordering.Application.Carts.Queries.Persistence;

namespace OrderPro.Modules.Ordering.Infrastructure.Carts.Queries;

internal sealed partial class CartQueryRepository(IDapperQueryExecutor<OrderingQueryModule> executor) : ICartQueryRepository
{
    public async Task<bool> IsOwnedAsync(Guid cartId, Guid actorUserId, CancellationToken cancellationToken)
    {
        const string existsSql = """
            SELECT CASE WHEN EXISTS (
                SELECT 1 FROM [ordering].Carts
                WHERE Id = @CartId AND UserId = @ActorUserId
            ) THEN 1 ELSE 0 END;
            """;
        return await executor.ExecuteScalarAsync<int>(QueryConsistency.Strong, "ordering.cart.owned", existsSql, new { CartId = cartId, ActorUserId = actorUserId }, cancellationToken) != 0;
    }
    public Task<CartCountResponse> CountAsync(Guid cartId, CancellationToken cancellationToken)
    {
        const string sql = $"""
            SELECT
                COUNT(*) AS {nameof(CartCountResponse.LineCount)},
                ISNULL(SUM(Quantity), 0) AS {nameof(CartCountResponse.TotalQuantity)}
            FROM [ordering].CartItems
            WHERE [CartId] = @CartId;
            """;
        return executor.QuerySingleAsync<CartCountResponse>(QueryConsistency.Strong, "ordering.cart.count", sql, new { CartId = cartId }, cancellationToken);
    }
}
