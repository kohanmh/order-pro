using OrderPro.Modules.Ordering.Domain;
using OrderPro.Modules.Ordering.Domain.Carts;
using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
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

        const string sql =
            """
            SELECT
                c.Id,
                c.CustomerId,
                c.StoreId,
                c.CouponCodes,
                c.RowVersion
            FROM [ordering].Carts AS c
            WHERE c.Id = @CartId AND c.UserId = @ActorUserId;

            SELECT
                i.Id,
                i.CartId,
                i.ProductId,
                i.VendorProductId,
                i.VendorId,
                i.VendorBranchId,
                i.PriceId,
                i.Quantity,
                i.ProductMinimumQuantity,
                i.ProductMaximumQuantity,
                i.PackSize,
                i.OfferMinimumQuantity,
                i.UnitPriceMinorUnits,
                i.Currency,
                i.PricedAtUtc,
                i.PriceValidFromUtc,
                i.PriceValidUntilUtc,
                i.RowVersion
            FROM [ordering].CartItems AS i
            WHERE i.CartId = @CartId
            ORDER BY i.Id;
            """;

        await using SqlMapper.GridReader grid = await connection.QueryMultipleAsync(new CommandDefinition(
            sql,
            new { request.CartId, request.ActorUserId }, cancellationToken: cancellationToken));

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
