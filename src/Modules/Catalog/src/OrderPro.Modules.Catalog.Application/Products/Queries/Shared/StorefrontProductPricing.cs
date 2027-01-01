using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Catalog.Application.Abstractions.Pricing;
using OrderPro.Modules.Catalog.Domain.Products;
using OrderPro.Modules.Catalog.PublicApi;
using OrderPro.Modules.Customers.PublicApi;
using OrderPro.Modules.Pricing.PublicApi;
using Microsoft.Extensions.Logging;

namespace OrderPro.Modules.Catalog.Application.Products.Queries.Shared;

internal interface IStorefrontProductPricing
{
    Task<Result<Guid[]>> EligibleProductIdsAsync(
        Guid storeId,
        Guid? vendorId,
        Guid? visitorVendorBranchId,
        IReadOnlyCollection<Guid>? productIds,
        IReadOnlySet<Guid>? visitorProductIds,
        CancellationToken cancellationToken);

    Task<Result<StoreProductScope>> ResolveScopeAsync(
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
    ICustomerDirectoryApi customerApi,
    IPricingQueryApi pricingApi,
    ICatalogProductDirectoryApi catalogApi,
    IProductPricePreview pricePreview,
    ILogger<StorefrontProductPricing>? logger = null)
    : IStorefrontProductPricing
{
    public Task<Result<Guid[]>> EligibleProductIdsAsync(
        Guid storeId,
        Guid? vendorId,
        Guid? visitorVendorBranchId,
        IReadOnlyCollection<Guid>? productIds,
        IReadOnlySet<Guid>? visitorProductIds,
        CancellationToken cancellationToken) =>
        StoreBranchProductResolver.EligibleProductIdsAsync(
            customerApi, pricingApi, catalogApi, storeId, vendorId, visitorVendorBranchId,
            productIds, visitorProductIds, cancellationToken);

    public Task<Result<StoreProductScope>> ResolveScopeAsync(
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
            catalogApi,
            storeId,
            vendorId,
            visitorVendorBranchId,
            scopedProductIds,
            visitorProductIds,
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

        var originalOrdering = scoped.ToDictionary(
            product => product.Id,
            product => (product.MinOrderQuantity, product.FirstValidOrderQuantity));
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
            : await PriceScopedAsync(quantityAdjusted, scope, customerId, storeId, cancellationToken);

        priced = ApplyFallbackOfferIdentity(priced, scope);
        priced = ApplyOfferOrderingConstraints(priced, scope, keepHigherFirstValidQuantity: true);

        IReadOnlyList<ProductCardResponse> discounted = await ProductCardDiscounts.ApplyAsync(
            pricePreview,
            priced,
            storefront,
            customerId,
            vendorId,
            cancellationToken);

        ProductCardResponse[] restored =
        [
            .. discounted.Select(product => product with
            {
                MinOrderQuantity = originalOrdering[product.Id].MinOrderQuantity,
                FirstValidOrderQuantity = originalOrdering[product.Id].FirstValidOrderQuantity,
                ListedPriceSource = product.ListedPriceId.HasValue
                    ? StorefrontPriceSources.VendorPrice
                    : StorefrontPriceSources.CatalogBasePrice
            })
        ];

        return ApplyOfferOrderingConstraints(restored, scope, keepHigherFirstValidQuantity: false);
    }

    private async Task<IReadOnlyList<ProductCardResponse>> PriceScopedAsync(
        IReadOnlyList<ProductCardResponse> products,
        StoreProductScope scope,
        Guid customerId,
        Guid storeId,
        CancellationToken cancellationToken)
    {
        Guid[] ambiguousIds = [.. scope.Offers.GroupBy(offer => offer.ProductId)
            .Where(group => group.Select(offer => offer.VendorBranchId).Distinct().Skip(1).Any())
            .Select(group => group.Key)];
        if (ambiguousIds.Length > 0)
        {
            logger?.LogWarning(
                "Storefront has multiple orderable branches for {ProductCount} products in store {StoreId}",
                ambiguousIds.Length,
                storeId);
            HashSet<Guid> blocked = [.. ambiguousIds];
            ProductCardResponse[] unambiguous = [.. products.Where(product => !blocked.Contains(product.Id))];
            if (unambiguous.Length == 0)
            {
                return [];
            }

            return await ProductCardVendorPrices.ApplyScopedAsync(
                pricingApi, unambiguous, scope, customerId, storeId, cancellationToken);
        }

        return await ProductCardVendorPrices.ApplyScopedAsync(
            pricingApi, products, scope, customerId, storeId, cancellationToken);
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

    internal static IReadOnlyList<ProductCardResponse> CompleteOfferDetails(
        IReadOnlyList<ProductCardResponse> cards,
        StoreProductScope scope) =>
        ApplyOfferOrderingConstraints(ApplyFallbackOfferIdentity(cards, scope), scope, keepHigherFirstValidQuantity: false);

    private static IReadOnlyList<ProductCardResponse> ApplyOfferOrderingConstraints(
        IReadOnlyList<ProductCardResponse> products,
        StoreProductScope scope,
        bool keepHigherFirstValidQuantity)
    {
        if (scope.Offers.Count == 0)
        {
            return products;
        }

        var offersByVendorProduct = scope.Offers
            .GroupBy(offer => offer.VendorProductId)
            .ToDictionary(group => group.Key, group => group.First());

        return
        [
            .. products.Select(product =>
            {
                if (product.ListedVendorProductId is not Guid vendorProductId
                    || !offersByVendorProduct.TryGetValue(vendorProductId, out StoreProductOffer? offer))
                {
                    return product;
                }

                int offerMinimum = Math.Max(1, offer.MinimumQuantity ?? product.MinOrderQuantity);
                OrderQuantityDecision bounds = CatalogPresentationPolicy.DescribeStorefrontQuantity(
                    product.MinOrderQuantity,
                    offer.MinimumQuantity,
                    product.MaxOrderQuantity,
                    product.PackSize);
                int minimum = bounds.EffectiveMinimum > 0
                    ? bounds.EffectiveMinimum
                    : Math.Max(product.MinOrderQuantity, offerMinimum);
                int firstValid = bounds.FirstValidQuantity ?? product.FirstValidOrderQuantity;

                return product with
                {
                    OfferMinimumQuantity = offerMinimum,
                    MinOrderQuantity = minimum,
                    FirstValidOrderQuantity = keepHigherFirstValidQuantity
                        ? Math.Max(product.FirstValidOrderQuantity, firstValid)
                        : firstValid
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
