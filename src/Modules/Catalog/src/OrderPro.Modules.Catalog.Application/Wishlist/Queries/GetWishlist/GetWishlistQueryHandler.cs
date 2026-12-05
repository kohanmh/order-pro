using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Storage;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Catalog.Application.Abstractions.Pricing;
using OrderPro.Modules.Catalog.Application.Products.Queries.Shared;
using OrderPro.Modules.Customers.PublicApi;
using OrderPro.Modules.Inventory.PublicApi;

namespace OrderPro.Modules.Catalog.Application.Wishlist.Queries.GetWishlist;

internal sealed class GetWishlistQueryHandler(
    IDbConnectionFactory dbConnectionFactory,
    ICustomerApi customerApi,
    IStorefrontProductPricing storefrontPricing,
    IInventoryApi inventoryApi,
    IStorageProvider storage)
    : IQueryHandler<GetWishlistQuery, IReadOnlyList<ProductCardResponse>>
{
    public async Task<Result<IReadOnlyList<ProductCardResponse>>> Handle(
        GetWishlistQuery request,
        CancellationToken cancellationToken)
    {
        Result<CatalogStorefrontContext?> storefront = await CatalogStorefrontScope.ResolveAsync(
            customerApi,
            request.UserId,
            request.CustomerId,
            request.StoreId,
            cancellationToken);
        if (storefront.IsFailure)
        {
            return Result.Failure<IReadOnlyList<ProductCardResponse>>(storefront.Error);
        }

        if (request.StoreId != Guid.Empty && storefront.Value is null)
        {
            return Array.Empty<ProductCardResponse>();
        }

        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);
        const string wishSql =
            """
            SELECT ProductId
            FROM [catalog].WishlistItems
            WHERE UserId = @UserId
            ORDER BY CreatedAtUtc DESC;
            """;

        Guid[] ids = (await connection.QueryAsync<Guid>(new CommandDefinition(wishSql, new { request.UserId }, cancellationToken: cancellationToken))).AsList().ToArray();
        ids = await CatalogStorefrontScope.FilterAllowedIdsAsync(connection, ids, storefront.Value, cancellationToken);
        if (request.VisitorProductIds is not null)
        {
            ids = [.. ids.Where(request.VisitorProductIds.Contains)];
        }

        if (ids.Length == 0)
        {
            return Array.Empty<ProductCardResponse>();
        }

        StoreProductScope storeProducts = StoreProductScope.Empty;
        if (storefront.Value is not null)
        {
            storeProducts = await storefrontPricing.ResolveScopeAsync(
                storefront.Value.StoreId,
                vendorId: null,
                request.VisitorVendorBranchId,
                ids,
                request.VisitorProductIds,
                cancellationToken);
            ids = [.. ids.Where(storeProducts.ProductIds.Contains)];
            if (ids.Length == 0)
            {
                return Array.Empty<ProductCardResponse>();
            }
        }

        IReadOnlyList<ProductCardRow> rows =
            await CatalogProductComposer.LoadActiveByIdsAsync(connection, ids, cancellationToken: cancellationToken);
        IReadOnlyList<ProductCardResponse> composed =
            await CatalogProductComposer.ComposeAsync(connection, request.UserId, rows, storage, cancellationToken: cancellationToken);

        IReadOnlyList<ProductCardResponse> priced = await storefrontPricing.ApplyAsync(
            composed,
            storefront.Value,
            storeProducts,
            request.CustomerId,
            request.StoreId,
            vendorId: null,
            quantities: null,
            cancellationToken);

        if (storefront.Value is not null)
        {
            IReadOnlyDictionary<Guid, bool> stock = await inventoryApi.GetPositiveStockMapAsync(
                request.StoreId,
                StoreBranchProductResolver.AvailabilityScopes(storeProducts, priced.Select(card => card.Id)),
                cancellationToken);
            priced =
            [
                .. priced.Select(card => card with
                {
                    InStock = stock.TryGetValue(card.Id, out bool available) && available
                })
            ];
        }

        var map = priced.ToDictionary(x => x.Id);
        return ids.Where(map.ContainsKey).Select(x => map[x]).ToArray();
    }
}
