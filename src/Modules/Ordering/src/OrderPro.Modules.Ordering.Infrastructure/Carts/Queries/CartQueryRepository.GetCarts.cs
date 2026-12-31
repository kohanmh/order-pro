using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Infrastructure.Data.Queries;
using OrderPro.Modules.Ordering.Application.Carts;
using OrderPro.Modules.Ordering.Application.Carts.Queries.GetCarts;
using OrderPro.Modules.Ordering.Application.Carts.Queries.GetCart;

namespace OrderPro.Modules.Ordering.Infrastructure.Carts.Queries;

internal sealed partial class CartQueryRepository
{
    public Task<(IReadOnlyList<CartReadRow> carts, IReadOnlyList<CartItemReadRow> items)> GetCartsAsync(Guid actorUserId, Guid? storeId, CancellationToken cancellationToken)
    {
        const string sql = $"""
            SELECT
                c.[Id]         AS {nameof(CartReadRow.Id)},
                c.[CustomerId] AS {nameof(CartReadRow.CustomerId)},
                c.[StoreId]    AS {nameof(CartReadRow.StoreId)},
                c.[CouponCodes]AS {nameof(CartReadRow.CouponCodes)},
                c.[RowVersion] AS {nameof(CartReadRow.RowVersion)}
            FROM [ordering].Carts AS c
            WHERE c.[UserId] = @ActorUserId
              AND c.[StoreId] = @StoreId
            ORDER BY c.[UpdatedAtUtc] DESC;

            SELECT
                i.[Id]                     AS {nameof(CartItemReadRow.Id)},
                i.[CartId]                 AS {nameof(CartItemReadRow.CartId)},
                i.[ProductId]              AS {nameof(CartItemReadRow.ProductId)},
                i.[VendorProductId]        AS {nameof(CartItemReadRow.VendorProductId)},
                i.[VendorId]               AS {nameof(CartItemReadRow.VendorId)},
                i.[VendorBranchId]         AS {nameof(CartItemReadRow.VendorBranchId)},
                i.[PriceId]                AS {nameof(CartItemReadRow.PriceId)},
                i.[Quantity]               AS {nameof(CartItemReadRow.Quantity)},
                i.[ProductMinimumQuantity] AS {nameof(CartItemReadRow.ProductMinimumQuantity)},
                i.[ProductMaximumQuantity] AS {nameof(CartItemReadRow.ProductMaximumQuantity)},
                i.[PackSize]               AS {nameof(CartItemReadRow.PackSize)},
                i.[OfferMinimumQuantity]   AS {nameof(CartItemReadRow.OfferMinimumQuantity)},
                i.[UnitPriceMinorUnits]    AS {nameof(CartItemReadRow.UnitPriceMinorUnits)},
                i.[Currency]               AS {nameof(CartItemReadRow.Currency)},
                i.[PricedAtUtc]            AS {nameof(CartItemReadRow.PricedAtUtc)},
                i.[PriceValidFromUtc]      AS {nameof(CartItemReadRow.PriceValidFromUtc)},
                i.[PriceValidUntilUtc]     AS {nameof(CartItemReadRow.PriceValidUntilUtc)},
                i.[RowVersion]             AS {nameof(CartItemReadRow.RowVersion)}
            FROM [ordering].CartItems AS i
            INNER JOIN [ordering].Carts AS c ON c.Id = i.CartId
            WHERE c.[UserId] = @ActorUserId
              AND c.[StoreId] = @StoreId
            ORDER BY i.Id;
            """;
        return executor.QueryBatchAsync(QueryConsistency.Strong, "ordering.carts.getcarts", sql, new { ActorUserId = actorUserId, StoreId = storeId },
            QueryResultSet.Read<CartReadRow>().Then(QueryResultSet.Read<CartItemReadRow>()), cancellationToken);
    }
}
