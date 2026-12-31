using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.Modules.Catalog.PublicApi;
using OrderPro.Modules.Customers.PublicApi;
using OrderPro.Modules.Engagement.PublicApi;
using OrderPro.Modules.Ordering.Application.Abstractions.Pricing;
using OrderPro.Modules.Ordering.Application.Carts.Queries.GetCart;
using OrderPro.Modules.Pricing.PublicApi;
using CatalogProductLookupItem = OrderPro.Modules.Ordering.Application.Abstractions.Catalog.CatalogProductLookupItem;

namespace OrderPro.Modules.Ordering.Application.Carts.Queries.GetCarts;

internal sealed class GetCartsQueryHandler(
    IDbConnectionFactory dbConnectionFactory,
    ICatalogQueryApi catalogApi,
    ICustomerStoreAccessApi customers,
    IPricingQueryApi pricing,
    IEngagementPricingApi engagement)
    : IQueryHandler<GetCartsQuery, IReadOnlyList<CartListItemResponse>>
{
    public async Task<Result<IReadOnlyList<CartListItemResponse>>> Handle(
        GetCartsQuery request,
        CancellationToken cancellationToken)
    {
        if (request.ActorUserId == Guid.Empty)
        {
            return Result.Failure<IReadOnlyList<CartListItemResponse>>(OrderingErrors.ActorRequired);
        }

        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);

        const string sql =
            $"""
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

        await using SqlMapper.GridReader grid =
            await connection.QueryMultipleAsync(new CommandDefinition(sql, new { request.ActorUserId, request.StoreId }, cancellationToken: cancellationToken));

        List<CartReadRow> carts = (await grid.ReadAsync<CartReadRow>()).AsList();
        List<CartItemReadRow> items = (await grid.ReadAsync<CartItemReadRow>()).AsList();
        (IReadOnlyDictionary<Guid, CatalogProductLookupItem> products,
            IReadOnlyDictionary<Guid, VendorBranchLookupItem> branches) = await CartLookups.LoadAsync(
            catalogApi,
            pricing,
            items.Select(item => item.ProductId),
            items.Select(item => item.VendorBranchId ?? Guid.Empty),
            cancellationToken);
        ILookup<Guid, CartItemReadRow> grouped = items.ToLookup(x => x.CartId);

        CartResponse[] mapped = [.. carts.Select(cart => CartReadMapper.Map(
            cart,
            grouped[cart.Id],
            false,
            products,
            branches))];
        IReadOnlyList<CartResponse> priced = await CartDisplayPriceApplier.ApplyAsync(
            mapped,
            catalogApi,
            customers,
            engagement,
            request.ActorUserId,
            request.BearerToken,
            cancellationToken);
        CartListItemResponse[] listed = [.. priced.Select(CartListItemResponse.From)];
        (_, _, string term) = PagingNormalizer.Normalize(1, 1, request.SearchTerm);
        if (term.Length == 0)
        {
            return listed;
        }

        return listed.Where(cart => Matches(cart, term)).ToArray();
    }

    private static bool Matches(CartListItemResponse cart, string term) =>
        cart.Id.ToString().Contains(term, StringComparison.OrdinalIgnoreCase)
        || cart.CustomerId.ToString().Contains(term, StringComparison.OrdinalIgnoreCase)
        || (cart.StoreId?.ToString().Contains(term, StringComparison.OrdinalIgnoreCase) ?? false)
        || cart.Currency.Contains(term, StringComparison.OrdinalIgnoreCase)
        || cart.CouponCodes.Any(code => code.Contains(term, StringComparison.OrdinalIgnoreCase))
        || cart.VendorBranches.Any(branch =>
            branch.VendorName.Contains(term, StringComparison.OrdinalIgnoreCase)
            || branch.VendorBranchName.Contains(term, StringComparison.OrdinalIgnoreCase)
            || branch.VendorId.ToString().Contains(term, StringComparison.OrdinalIgnoreCase)
            || branch.VendorBranchId.ToString().Contains(term, StringComparison.OrdinalIgnoreCase)
            || branch.Items.Any(item =>
                item.Product.Name.Contains(term, StringComparison.OrdinalIgnoreCase)
                || item.Product.Id.ToString().Contains(term, StringComparison.OrdinalIgnoreCase)));
}
