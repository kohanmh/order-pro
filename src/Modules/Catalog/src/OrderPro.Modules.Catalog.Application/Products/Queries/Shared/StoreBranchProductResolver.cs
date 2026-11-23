using OrderPro.Modules.Catalog.Application.Abstractions.Customers;
using OrderPro.Modules.Customers.PublicApi;
using OrderPro.Modules.Pricing.PublicApi;

namespace OrderPro.Modules.Catalog.Application.Products.Queries.Shared;

internal sealed record StoreBranchProducts(
    Guid VendorBranchId,
    IReadOnlyList<Guid> ProductIds);

internal sealed record StoreProductScope(
    Guid[] ProductIds,
    IReadOnlyList<StoreBranchProducts> Branches)
{
    public static StoreProductScope Empty { get; } = new([], []);
}

internal static class StoreBranchProductResolver
{
    public static async Task<StoreProductScope> ResolveAsync(
        ICustomerApi customerApi,
        IPricingApi pricingApi,
        Guid storeId,
        Guid? vendorId,
        CancellationToken cancellationToken)
    {
        IReadOnlyList<Guid> branchIds =
            await customerApi.GetStoreVendorBranchIdsAsync(storeId, cancellationToken);
        if (branchIds.Count == 0)
        {
            return StoreProductScope.Empty;
        }

        IReadOnlyList<PricingActiveBranchProduct> activeProducts =
            await pricingApi.GetActiveBranchProductsAsync(branchIds, cancellationToken);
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

        return new StoreProductScope(
            [.. branches.SelectMany(branch => branch.ProductIds).Distinct()],
            branches);
    }

    public static BranchProductAvailabilityScope[] AvailabilityScopes(
        StoreProductScope storeProducts,
        IEnumerable<Guid> productIds)
    {
        var selectedProductIds = productIds.ToHashSet();
        return
        [
            .. storeProducts.Branches
                .Select(branch => new BranchProductAvailabilityScope(
                    branch.VendorBranchId,
                    [.. branch.ProductIds.Where(selectedProductIds.Contains)]))
                .Where(scope => scope.ProductIds.Count > 0)
        ];
    }
}
