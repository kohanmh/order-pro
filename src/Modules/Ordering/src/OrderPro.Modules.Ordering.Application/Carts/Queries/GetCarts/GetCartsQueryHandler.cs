using OrderPro.Modules.Ordering.Domain;
using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Ordering.Application.Abstractions.Catalog;
using OrderPro.Modules.Ordering.Application.Abstractions.Customers;
using OrderPro.Modules.Ordering.Application.Abstractions.Engagement;
using OrderPro.Modules.Ordering.Application.Abstractions.Pricing;
using OrderPro.Modules.Ordering.Application.Carts;
using OrderPro.Modules.Ordering.Application.Carts.Queries.GetCart;

namespace OrderPro.Modules.Ordering.Application.Carts.Queries.GetCarts;

internal sealed class GetCartsQueryHandler(
    IDbConnectionFactory dbConnectionFactory,
    ICatalogProductLookupClient catalog,
    IVendorBranchLookupClient vendorBranches,
    ICatalogRuleClient catalogRules,
    ICustomerRuleClient customerRules,
    IEngagementDiscountClient discounts)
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
            """
            SELECT
                c.[Id],
                c.[CustomerId],
                c.[StoreId],
                c.[CouponCodes],
                c.[RowVersion]
            FROM [ordering].Carts AS c
            WHERE c.[UserId] = @ActorUserId
              AND c.[StoreId] = @StoreId
            ORDER BY c.[UpdatedAtUtc] DESC;

            SELECT
                i.[Id],
                i.[CartId],
                i.[ProductId],
                i.[VendorProductId],
                i.[VendorId],
                i.[VendorBranchId],
                i.[PriceId],
                i.[Quantity],
                i.[ProductMinimumQuantity],
                i.[ProductMaximumQuantity],
                i.[PackSize],
                i.[OfferMinimumQuantity],
                i.[UnitPriceMinorUnits],
                i.[Currency],
                i.[PricedAtUtc],
                i.[PriceValidFromUtc],
                i.[PriceValidUntilUtc],
                i.[RowVersion]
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
            catalog,
            vendorBranches,
            items.Select(item => item.ProductId),
            items.Select(item => item.VendorBranchId ?? Guid.Empty),
            request.BearerToken,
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
            catalogRules,
            customerRules,
            discounts,
            request.BearerToken,
            cancellationToken);
        return priced.Select(CartListItemResponse.From).ToArray();
    }
}
