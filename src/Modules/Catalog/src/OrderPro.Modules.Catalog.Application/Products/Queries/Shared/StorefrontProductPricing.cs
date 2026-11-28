using OrderPro.Modules.Catalog.Application.Abstractions.Pricing;
using OrderPro.Modules.Customers.PublicApi;
using OrderPro.Modules.Pricing.PublicApi;

namespace OrderPro.Modules.Catalog.Application.Products.Queries.Shared;

internal interface IStorefrontProductPricing
{
    Task<StoreProductScope> ResolveScopeAsync(
        Guid storeId,
        Guid? vendorId,
        Guid? visitorVendorBranchId,
        IReadOnlyCollection<Guid>? productIds,
        IReadOnlySet<Guid>? visitorProductIds,
        CancellationToken cancellationToken);

    Task<IReadOnlyList<ProductCardResponse>> ApplyAsync(
        IReadOnlyList<ProductCardResponse> products,
        CatalogStorefrontContext? storefront,
        StoreProductScope scope,
        Guid customerId,
        Guid storeId,
        Guid? vendorId,
        IReadOnlyDictionary<Guid, int>? quantities,
        CancellationToken cancellationToken);
}

internal sealed class StorefrontProductPricing(
    ICustomerApi customerApi,
    IPricingApi pricingApi,
    IProductPricePreview pricePreview)
    : IStorefrontProductPricing
{
    public Task<StoreProductScope> ResolveScopeAsync(
        Guid storeId,
        Guid? vendorId,
        Guid? visitorVendorBranchId,
        IReadOnlyCollection<Guid>? productIds,
        IReadOnlySet<Guid>? visitorProductIds,
        CancellationToken cancellationToken)
    {
        IReadOnlyCollection<Guid>? scopedProductIds = ProductScope(productIds, visitorProductIds);
        return StoreBranchProductResolver.ResolveAsync(
            customerApi,
            pricingApi,
            storeId,
            vendorId,
            visitorVendorBranchId,
            scopedProductIds,
            cancellationToken);
    }

    public async Task<IReadOnlyList<ProductCardResponse>> ApplyAsync(
        IReadOnlyList<ProductCardResponse> products,
        CatalogStorefrontContext? storefront,
        StoreProductScope scope,
        Guid customerId,
        Guid storeId,
        Guid? vendorId,
        IReadOnlyDictionary<Guid, int>? quantities,
        CancellationToken cancellationToken)
    {
        if (products.Count == 0)
        {
            return products;
        }

        IReadOnlyList<ProductCardResponse> scoped = products;
        if (storeId != Guid.Empty)
        {
            if (scope.ProductIds.Length == 0 || scope.Branches.Count == 0)
            {
                return [];
            }

            HashSet<Guid> allowedProductIds = scope.ProductIds.ToHashSet();
            scoped = [.. products.Where(product => allowedProductIds.Contains(product.Id))];
            if (scoped.Count == 0)
            {
                return [];
            }
        }

        var originalQuantities = scoped.ToDictionary(
            product => product.Id,
            product => product.FirstValidOrderQuantity);
        ProductCardResponse[] quantityAdjusted =
        [
            .. scoped.Select(product => product with
            {
                FirstValidOrderQuantity = Math.Max(
                    1,
                    quantities?.GetValueOrDefault(product.Id)
                        ?? product.FirstValidOrderQuantity)
            })
        ];

        IReadOnlyList<ProductCardResponse> priced = storeId == Guid.Empty
            ? await ProductCardVendorPrices.ApplyAsync(
                pricingApi,
                quantityAdjusted,
                vendorId,
                customerId,
                storeId,
                cancellationToken)
            : await ProductCardVendorPrices.ApplyAsync(
                pricingApi,
                quantityAdjusted,
                vendorId,
                customerId,
                storeId,
                [.. scope.Branches.Select(branch => branch.VendorBranchId).Distinct()],
                cancellationToken);

        priced = ApplyFallbackOfferIdentity(priced, scope);

        IReadOnlyList<ProductCardResponse> discounted = await ProductCardDiscounts.ApplyAsync(
            pricePreview,
            priced,
            storefront,
            customerId,
            vendorId,
            cancellationToken);

        return
        [
            .. discounted.Select(product => product with
            {
                FirstValidOrderQuantity = originalQuantities[product.Id],
                ListedPriceSource = product.ListedPriceId.HasValue
                    ? StorefrontPriceSources.VendorPrice
                    : StorefrontPriceSources.CatalogBasePrice
            })
        ];
    }

    private static IReadOnlyList<ProductCardResponse> ApplyFallbackOfferIdentity(
        IReadOnlyList<ProductCardResponse> products,
        StoreProductScope scope)
    {
        if (scope.Offers.Count == 0)
        {
            return products;
        }

        var offersByProduct = scope.Offers
            .GroupBy(offer => offer.ProductId)
            .ToDictionary(group => group.Key, group => group.ToArray());

        return
        [
            .. products.Select(product =>
            {
                if (product.ListedVendorProductId.HasValue
                    || !offersByProduct.TryGetValue(product.Id, out StoreProductOffer[]? offers))
                {
                    return product;
                }

                StoreProductOffer selected = offers
                    .OrderBy(offer => offer.MinimumQuantity ?? product.MinOrderQuantity)
                    .ThenBy(offer => offer.VendorBranchId)
                    .ThenBy(offer => offer.VendorProductId)
                    .First();

                return product with
                {
                    ListedVendorId = selected.VendorId,
                    ListedVendorBranchId = selected.VendorBranchId,
                    ListedVendorProductId = selected.VendorProductId
                };
            })
        ];
    }

    private static IReadOnlyCollection<Guid>? ProductScope(
        IReadOnlyCollection<Guid>? productIds,
        IReadOnlySet<Guid>? visitorProductIds)
    {
        if (visitorProductIds is null)
        {
            return productIds;
        }

        return productIds is null
            ? [.. visitorProductIds]
            : [.. productIds.Where(visitorProductIds.Contains).Distinct()];
    }
}

internal static class StorefrontPriceSources
{
    public const string VendorPrice = "vendor_price";
    public const string CatalogBasePrice = "catalog_base_price";
}
