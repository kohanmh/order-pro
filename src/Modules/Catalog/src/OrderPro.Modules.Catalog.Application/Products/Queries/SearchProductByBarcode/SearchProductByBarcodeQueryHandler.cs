using OrderPro.Modules.Catalog.Application.ProductStockAlerts.Queries;
using OrderPro.Modules.Catalog.Domain.Products;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Storage;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Catalog.Application.Abstractions.Identity;
using OrderPro.Modules.Catalog.Application.Abstractions.Pricing;
using OrderPro.Modules.Catalog.Application.Products.Queries.Shared;
using OrderPro.Modules.Customers.PublicApi;
using OrderPro.Modules.Inventory.PublicApi;

namespace OrderPro.Modules.Catalog.Application.Products.Queries.SearchProductByBarcode;

internal sealed class SearchProductByBarcodeQueryHandler(
    IProductCardQueryRepository productCards,
    IUserProductAccess productAccess,
    IStorefrontProductPricing storefrontPricing,
    ICustomerStoreAccessApi customerApi,
    IInventoryAvailabilityApi inventoryApi,
    IProductStockAlertQueryRepository productStockAlerts,
    IStorageProvider storage)
    : IQueryHandler<SearchProductByBarcodeQuery, ProductCardResponse>
{
    public async Task<Result<ProductCardResponse>> Handle(
        SearchProductByBarcodeQuery request,
        CancellationToken cancellationToken)
    {
        string key = (request.Barcode ?? string.Empty).Trim();
        if (key.Length is 0 or > 100)
        {
            return Result.Failure<ProductCardResponse>(ProductErrors.BarcodeRequired);
        }

        // Same storefront contract as product detail: missing scope is a 400, not a null Result (500).
        if (request.CustomerId == Guid.Empty || request.StoreId == Guid.Empty)
        {
            return Result.Failure<ProductCardResponse>(ProductErrors.ContextRequired);
        }

        Result<CatalogStorefrontContext?> storefront = await CatalogStorefrontScope.ResolveAsync(
            customerApi,
            request.UserId,
            request.CustomerId,
            request.StoreId,
            cancellationToken);
        if (storefront.IsFailure)
        {
            return Result.Failure<ProductCardResponse>(storefront.Error);
        }

        if (storefront.Value is null)
        {
            return Result.Failure<ProductCardResponse>(ProductErrors.StoreNotAllowed);
        }

        string sku = key.ToUpperInvariant();
        IReadOnlyList<ProductCardRow> rows = await productCards.FindByBarcodeAsync(key, sku, cancellationToken);
        Result<ProductCardRow> matched = SelectActive(rows);
        if (matched.IsFailure)
        {
            return Result.Failure<ProductCardResponse>(matched.Error);
        }

        ProductCardRow row = matched.Value;
        if (request.VisitorProductIds is not null && !request.VisitorProductIds.Contains(row.Id))
        {
            return Result.Failure<ProductCardResponse>(ProductErrors.BarcodeNotFound);
        }

        Result<StoreProductScope> resolvedScope = await storefrontPricing.ResolveScopeAsync(
            request.StoreId,
            vendorId: null,
            request.VisitorVendorBranchId,
            [row.Id],
            request.VisitorProductIds,
            cancellationToken);
        if (resolvedScope.IsFailure)
        {
            return Result.Failure<ProductCardResponse>(resolvedScope.Error);
        }

        StoreProductScope storeProducts = resolvedScope.Value;
        if (!storeProducts.ProductIds.Contains(row.Id))
        {
            return Result.Failure<ProductCardResponse>(ProductErrors.BarcodeNotFound);
        }

        if (!await CatalogStorefrontScope.AllowsProductAsync(productCards, row.Id, storefront.Value, cancellationToken))
        {
            return Result.Failure<ProductCardResponse>(ProductErrors.BarcodeNotFound);
        }

        Result<HashSet<Guid>?> allowed = await UserCategoryScope.ExpandAsync(
            productAccess,
            productCards,
            request.UserId,
            cancellationToken);
        if (allowed.IsFailure)
        {
            return Result.Failure<ProductCardResponse>(allowed.Error);
        }

        if (allowed.Value is not null)
        {
            IReadOnlyList<Guid> productCategories = await productCards.LoadAssignedCategoryIdsAsync(row.Id, cancellationToken);
            if (!UserCategoryScope.Allows(allowed.Value, productCategories))
            {
                return Result.Failure<ProductCardResponse>(ProductErrors.BarcodeNotFound);
            }
        }

        IReadOnlyList<ProductCardResponse> composed =
            await CatalogProductComposer.ComposeAsync(productCards, request.UserId, [row], storage, cancellationToken: cancellationToken);
        IReadOnlyList<ProductCardResponse> discounted = await storefrontPricing.ApplyAsync(
            composed,
            storefront.Value,
            storeProducts,
            request.CustomerId,
            request.StoreId,
            vendorId: null,
            quantities: null,
            cancellationToken);
        Result<IReadOnlyList<ProductCardResponse>> stockLookup = await StorefrontStock.ApplyAsync(
            inventoryApi, request.StoreId, discounted, cancellationToken);
        if (stockLookup.IsFailure)
        {
            return Result.Failure<ProductCardResponse>(stockLookup.Error);
        }

        IReadOnlyList<ProductCardResponse> stocked = stockLookup.Value;
        stocked = await CatalogStockAlert.ApplyAsync(
            productStockAlerts, stocked, request.UserId, storefront.Value, cancellationToken);
        return stocked.Count == 0
            ? Result.Failure<ProductCardResponse>(ProductErrors.BarcodeNotFound)
            : Result.Success(stocked[0]);
    }

    internal static Result<ProductCardRow> SelectActive(IReadOnlyList<ProductCardRow> rows)
    {
        foreach (ProductCardRow row in rows)
        {
            if (row.IsActive)
            {
                return row;
            }
        }

        return rows.Count == 0
            ? Result.Failure<ProductCardRow>(ProductErrors.BarcodeNotFound)
            : Result.Failure<ProductCardRow>(ProductErrors.Inactive);
    }
}
