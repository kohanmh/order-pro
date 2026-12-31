using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Infrastructure.Data.Queries;
using OrderPro.Modules.Ordering.Application.Carts.Queries.GetCartQuantitySnapshot;
using OrderPro.Modules.Ordering.PublicApi;

namespace OrderPro.Modules.Ordering.Infrastructure.Carts.Queries;

internal sealed partial class CartQueryRepository
{
    public Task<(Guid? CartId, PromotionCartQuantityLine[] Lines)> LoadQuantitySnapshotAsync(GetCartQuantitySnapshotQuery request, CancellationToken cancellationToken)
    {
        const string sql = """
            SELECT TOP (1)
                c.[Id] AS CartId
            FROM [ordering].[Carts] AS c
            WHERE c.[UserId] = @ActorUserId
              AND c.[CustomerId] = @CustomerId
              AND c.[StoreId] = @StoreId
              AND (@CartId IS NULL OR c.[Id] = @CartId)
            ORDER BY c.[UpdatedAtUtc] DESC, c.[Id] DESC;

            SELECT
                i.[ProductId] AS ProductId,
                i.[VendorId] AS VendorId,
                i.[Quantity] AS Quantity,
                i.[UnitPriceMinorUnits] AS UnitPriceMinorUnits
            FROM [ordering].[CartItems] AS i
            INNER JOIN [ordering].[Carts] AS c ON c.[Id] = i.[CartId]
            WHERE c.[UserId] = @ActorUserId
              AND c.[CustomerId] = @CustomerId
              AND c.[StoreId] = @StoreId
              AND c.[Id] = (
                    SELECT TOP (1) latest.[Id]
                    FROM [ordering].[Carts] AS latest
                    WHERE latest.[UserId] = @ActorUserId
                      AND latest.[CustomerId] = @CustomerId
                      AND latest.[StoreId] = @StoreId
                      AND (@CartId IS NULL OR latest.[Id] = @CartId)
                    ORDER BY latest.[UpdatedAtUtc] DESC, latest.[Id] DESC
              )
            ORDER BY i.[Id];
            """;
        return executor.QueryBatchAsync(QueryConsistency.Strong, "ordering.cart.quantity-snapshot", sql,
            new { request.ActorUserId, request.CustomerId, request.StoreId, CartId = request.CartId is Guid cartId && cartId != Guid.Empty ? cartId : (Guid?)null },
            QueryResultSet.Read<Guid?>().Select(static rows => rows.SingleOrDefault())
                .Then(QueryResultSet.Read<PromotionCartQuantityLine>()).Select(static x => (x.First, x.Next.ToArray())), cancellationToken);
    }
}
