using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.BuildingBlocks.Application.Storage;
using OrderPro.Modules.Catalog.Application.Products.Queries.Shared;
using OrderPro.Modules.Catalog.Domain.ProductStockAlerts;
using OrderPro.Modules.Customers.PublicApi;
using OrderPro.Modules.Inventory.PublicApi;

namespace OrderPro.Modules.Catalog.Application.Wishlist.Queries.GetWishlist;

internal sealed class GetWishlistQueryHandler(
    IDbConnectionFactory dbConnectionFactory,
    ICustomerApi customerApi,
    IStorefrontProductPricing storefrontPricing,
    IInventoryApi inventoryApi,
    IProductStockAlertRepository productStockAlerts,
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
            SELECT 
                [ProductId]
            FROM [catalog].WishlistItems
            WHERE [UserId] = @UserId
            ORDER BY [CreatedAtUtc] DESC;
            """;

        Guid[] ids = (await connection.QueryAsync<Guid>(
            new CommandDefinition(wishSql, new { request.UserId }, cancellationToken: cancellationToken))).AsList().ToArray();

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
            Result<StoreProductScope> resolvedScope = await storefrontPricing.ResolveScopeAsync(
                storefront.Value.StoreId,
                vendorId: null,
                request.VisitorVendorBranchId,
                ids,
                request.VisitorProductIds,
                cancellationToken);
            if (resolvedScope.IsFailure)
            {
                return Result.Failure<IReadOnlyList<ProductCardResponse>>(resolvedScope.Error);
            }

            storeProducts = resolvedScope.Value;
            ids = [.. ids.Where(storeProducts.ProductIds.Contains)];
            if (ids.Length == 0)
            {
                return Array.Empty<ProductCardResponse>();
            }
        }

        IReadOnlyList<ProductCardRow> rows =
            await CatalogProductComposer.LoadActiveByIdsAsync(connection, ids, cancellationToken: cancellationToken);
        rows = [.. rows.Where(row => row.VendorId is Guid owner && owner != Guid.Empty)];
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
            Result<IReadOnlyList<ProductCardResponse>> stocked = await StorefrontStock.ApplyAsync(
                inventoryApi, request.StoreId, priced, cancellationToken);
            if (stocked.IsFailure)
            {
                return Result.Failure<IReadOnlyList<ProductCardResponse>>(stocked.Error);
            }

            priced = stocked.Value;
            priced = await CatalogStockAlert.ApplyAsync(
                productStockAlerts, priced, request.UserId, storefront.Value, cancellationToken);
        }

        var map = priced.ToDictionary(x => x.Id);
        ProductCardResponse[] items = [.. ids.Where(map.ContainsKey).Select(x => map[x])];
        (_, _, string term) = PagingNormalizer.Normalize(1, 1, request.SearchTerm);
        if (term.Length == 0)
        {
            return items;
        }

        return items.Where(item => Matches(item, term)).ToArray();
    }

    private static bool Matches(ProductCardResponse item, string term) =>
        item.Id.ToString().Contains(term, StringComparison.OrdinalIgnoreCase)
        || item.Name.Contains(term, StringComparison.OrdinalIgnoreCase)
        || item.Slug.Contains(term, StringComparison.OrdinalIgnoreCase)
        || item.Sku.Contains(term, StringComparison.OrdinalIgnoreCase)
        || item.Barcode.Contains(term, StringComparison.OrdinalIgnoreCase)
        || item.Description.Contains(term, StringComparison.OrdinalIgnoreCase)
        || (item.Brand?.Name.Contains(term, StringComparison.OrdinalIgnoreCase) ?? false)
        || item.Categories.Any(category => category.Name.Contains(term, StringComparison.OrdinalIgnoreCase));
}
