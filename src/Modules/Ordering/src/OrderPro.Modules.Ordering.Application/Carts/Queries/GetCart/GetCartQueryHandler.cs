using OrderPro.Modules.Ordering.Domain.Carts;
using OrderPro.Modules.Catalog.PublicApi;
using OrderPro.Modules.Ordering.Application.Abstractions.Catalog;
using OrderPro.Modules.Ordering.Application.Abstractions.Customers;
using OrderPro.Modules.Ordering.Application.Abstractions.Engagement;
using OrderPro.Modules.Ordering.Application.Abstractions.Pricing;
using OrderPro.Modules.Pricing.PublicApi;
using CatalogProductLookupItem = OrderPro.Modules.Ordering.Application.Abstractions.Catalog.CatalogProductLookupItem;

namespace OrderPro.Modules.Ordering.Application.Carts.Queries.GetCart;

internal sealed class GetCartQueryHandler(
    IDbConnectionFactory dbConnectionFactory,
    ICatalogApi catalog,
    IPricingApi pricing,
    ICatalogRuleClient catalogRules,
    ICustomerRuleClient customerRules,
    IEngagementDiscountClient discounts)
    : IQueryHandler<GetCartQuery, CartResponse>
{
    public async Task<Result<CartResponse>> Handle(GetCartQuery request, CancellationToken cancellationToken)
    {
        if (request.ActorUserId == Guid.Empty)
        {
            return Result.Failure<CartResponse>(OrderingErrors.ActorRequired);
        }

        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);

        string sql =
            $"""
            SELECT
                c.[Id]            AS {nameof(CartReadRow.Id)},
                c.[CustomerId]    AS {nameof(CartReadRow.CustomerId)},
                c.[StoreId]       AS {nameof(CartReadRow.StoreId)},
                c.[CouponCodes]   AS {nameof(CartReadRow.CouponCodes)},
                c.[RowVersion]    AS {nameof(CartReadRow.RowVersion)}
            FROM [ordering].[Carts] AS c
            WHERE c.[Id] = @CartId 
              AND c.[UserId] = @ActorUserId;

            SELECT
                i.[Id]                      AS {nameof(CartItemReadRow.Id)},
                i.[CartId]                  AS {nameof(CartItemReadRow.CartId)},
                i.[ProductId]               AS {nameof(CartItemReadRow.ProductId)},
                i.[VendorProductId]         AS {nameof(CartItemReadRow.VendorProductId)},
                i.[VendorId]                AS {nameof(CartItemReadRow.VendorId)},
                i.[VendorBranchId]          AS {nameof(CartItemReadRow.VendorBranchId)},
                i.[PriceId]                 AS {nameof(CartItemReadRow.PriceId)},
                i.[Quantity]                AS {nameof(CartItemReadRow.Quantity)},
                i.[ProductMinimumQuantity]  AS {nameof(CartItemReadRow.ProductMinimumQuantity)},
                i.[ProductMaximumQuantity]  AS {nameof(CartItemReadRow.ProductMaximumQuantity)},
                i.[PackSize]                AS {nameof(CartItemReadRow.PackSize)},
                i.[OfferMinimumQuantity]    AS {nameof(CartItemReadRow.OfferMinimumQuantity)},
                i.[UnitPriceMinorUnits]     AS {nameof(CartItemReadRow.UnitPriceMinorUnits)},
                i.[Currency]                AS {nameof(CartItemReadRow.Currency)},
                i.[PricedAtUtc]             AS {nameof(CartItemReadRow.PricedAtUtc)},
                i.[PriceValidFromUtc]       AS {nameof(CartItemReadRow.PriceValidFromUtc)},
                i.[PriceValidUntilUtc]      AS {nameof(CartItemReadRow.PriceValidUntilUtc)},
                i.[RowVersion]              AS {nameof(CartItemReadRow.RowVersion)}
            FROM [ordering].[CartItems] AS i
            WHERE i.[CartId] = @CartId
            ORDER BY i.[Id];
            """;

        await using SqlMapper.GridReader grid = await connection.QueryMultipleAsync(
            new CommandDefinition(sql, new { request.CartId, request.ActorUserId }, cancellationToken: cancellationToken));

        CartReadRow? cart = await grid.ReadSingleOrDefaultAsync<CartReadRow>();
        if (cart is null)
        {
            return Result.Failure<CartResponse>(CartErrors.NotFound(request.CartId));
        }

        List<CartItemReadRow> items = (await grid.ReadAsync<CartItemReadRow>()).AsList();

        (IReadOnlyDictionary<Guid, CatalogProductLookupItem> products,
            IReadOnlyDictionary<Guid, VendorBranchLookupItem> branches) = await CartLookups.LoadAsync(
            catalog,
            pricing,
            items.Select(item => item.ProductId),
            items.Select(item => item.VendorBranchId ?? Guid.Empty),
            cancellationToken);

        return await CartDisplayPriceApplier.ApplyCartAsync(
            CartReadMapper.Map(cart, items, false, products, branches),
            catalogRules,
            customerRules,
            discounts,
            request.BearerToken,
            cancellationToken);
    }
}
