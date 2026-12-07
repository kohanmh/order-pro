using OrderPro.Modules.Inventory.PublicApi;
using OrderPro.Modules.Customers.PublicApi;
using OrderPro.Modules.Pricing.PublicApi;

namespace OrderPro.Modules.Catalog.Application.Products.Queries.Shared;

internal sealed record StoreBranchProducts(
    Guid VendorBranchId,
    IReadOnlyList<Guid> ProductIds);

internal sealed record StoreProductOffer(
    Guid VendorId,
    Guid VendorBranchId,
    Guid ProductId,
    Guid VendorProductId,
    int? MinimumQuantity);

internal sealed record StoreProductScope(
    Guid[] ProductIds,
    IReadOnlyList<StoreBranchProducts> Branches,
    IReadOnlyList<StoreProductOffer> Offers)
{
    public static StoreProductScope Empty { get; } = new([], [], []);

    public StoreProductScope RestrictToVendors(IReadOnlySet<Guid> vendorIds)
    {
        if (vendorIds.Count == 0)
        {
            return this;
        }

        StoreProductOffer[] offers = [.. Offers.Where(offer => vendorIds.Contains(offer.VendorId))];
        StoreBranchProducts[] branches = [.. offers.GroupBy(offer => offer.VendorBranchId)
            .Select(group => new StoreBranchProducts(
                group.Key, [.. group.Select(offer => offer.ProductId).Distinct()]))];
        return new StoreProductScope(
            [.. offers.Select(offer => offer.ProductId).Distinct()], branches, offers);
    }
}

internal static class StoreBranchProductResolver
{
    public static async Task<Guid[]> EligibleProductIdsAsync(
        ICustomerApi customerApi,
        IPricingApi pricingApi,
        Guid storeId,
        Guid? vendorId,
        Guid? allowedVendorBranchId,
        IReadOnlyCollection<Guid>? candidateProductIds,
        IReadOnlySet<Guid>? visitorProductIds,
        CancellationToken cancellationToken)
    {
        Guid[] branchIds = [.. (await customerApi.GetStoreVendorBranchIdsAsync(
                storeId, cancellationToken)).Where(id => id != Guid.Empty).Distinct()];
        if (allowedVendorBranchId is Guid branchId)
        {
            branchIds = [.. branchIds.Where(id => id == branchId)];
        }

        if (branchIds.Length == 0)
        {
            return [];
        }

        IReadOnlyCollection<Guid>? selectedIds = candidateProductIds;
        if (visitorProductIds is not null)
        {
            selectedIds = selectedIds is null
                ? [.. visitorProductIds]
                : [.. selectedIds.Where(visitorProductIds.Contains)];
        }

        if (selectedIds is { Count: 0 })
        {
            return [];
        }

        return [.. await pricingApi.GetActiveProductIdsForBranchesAsync(
            branchIds, vendorId, selectedIds, cancellationToken)];
    }

    public static async Task<StoreProductScope> ResolveAsync(
        ICustomerApi customerApi,
        IPricingApi pricingApi,
        Guid storeId,
        Guid? vendorId,
        CancellationToken cancellationToken)
    {
        return await ResolveAsync(
            customerApi,
            pricingApi,
            storeId,
            vendorId,
            allowedVendorBranchId: null,
            cancellationToken);
    }

    public static async Task<StoreProductScope> ResolveAsync(
        ICustomerApi customerApi,
        IPricingApi pricingApi,
        Guid storeId,
        Guid? vendorId,
        Guid? allowedVendorBranchId,
        CancellationToken cancellationToken)
    {
        return await ResolveAsync(
            customerApi,
            pricingApi,
            storeId,
            vendorId,
            allowedVendorBranchId,
            productIds: null,
            cancellationToken);
    }

    public static async Task<StoreProductScope> ResolveAsync(
        ICustomerApi customerApi,
        IPricingApi pricingApi,
        Guid storeId,
        Guid? vendorId,
        Guid? allowedVendorBranchId,
        IReadOnlyCollection<Guid>? productIds,
        CancellationToken cancellationToken)
    {
        Guid[] branchIds =
        [
            .. (await customerApi.GetStoreVendorBranchIdsAsync(storeId, cancellationToken))
                .Where(id => id != Guid.Empty)
                .Distinct()
        ];
        if (allowedVendorBranchId is Guid branchId)
        {
            branchIds = [.. branchIds.Where(id => id == branchId)];
        }

        if (branchIds.Length == 0)
        {
            return StoreProductScope.Empty;
        }

        IReadOnlyList<PricingActiveBranchProduct> activeProducts;
        if (productIds is null)
        {
            activeProducts = await pricingApi.GetActiveBranchProductsAsync(branchIds, cancellationToken);
        }
        else
        {
            var loaded = new List<PricingActiveBranchProduct>();
            foreach (Guid[] batch in productIds.Where(id => id != Guid.Empty).Distinct().Chunk(500))
            {
                loaded.AddRange(await pricingApi.GetActiveBranchProductsAsync(
                    branchIds,
                    batch,
                    cancellationToken));
            }

            activeProducts = loaded;
        }
        IEnumerable<PricingActiveBranchProduct> applicable = activeProducts
            .Where(item => item.VendorBranchId != Guid.Empty && item.ProductId != Guid.Empty);
        if (vendorId is Guid selectedVendorId)
        {
            applicable = applicable.Where(item => item.VendorId == selectedVendorId);
        }

        StoreBranchProducts[] branches =
        [
            .. applicable
                .GroupBy(item => item.VendorBranchId)
                .Select(group => new StoreBranchProducts(
                    group.Key,
                    [.. group.Select(item => item.ProductId).Distinct()]))
        ];

        StoreProductOffer[] offers =
        [
            .. applicable
                .Where(item => item.VendorProductId != Guid.Empty)
                .Select(item => new StoreProductOffer(
                    item.VendorId,
                    item.VendorBranchId,
                    item.ProductId,
                    item.VendorProductId,
                    item.MinimumQuantity))
                .Distinct()
        ];

        return new StoreProductScope(
            [.. branches.SelectMany(branch => branch.ProductIds).Distinct()],
            branches,
            offers);
    }

    public static InventoryBranchProductScope[] AvailabilityScopes(
        StoreProductScope storeProducts,
        IEnumerable<Guid> productIds)
    {
        var selectedProductIds = productIds.ToHashSet();
        return
        [
            .. storeProducts.Branches
                .Select(branch => new InventoryBranchProductScope(
                    branch.VendorBranchId,
                    [.. branch.ProductIds.Where(selectedProductIds.Contains)]))
                .Where(scope => scope.ProductIds.Count > 0)
        ];
    }
}
