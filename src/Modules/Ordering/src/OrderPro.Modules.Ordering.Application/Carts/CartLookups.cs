using OrderPro.Modules.Catalog.PublicApi;
using OrderPro.Modules.Ordering.Application.Abstractions.Pricing;
using OrderPro.Modules.Pricing.PublicApi;
using CatalogProductLookupItem = OrderPro.Modules.Ordering.Application.Abstractions.Catalog.CatalogProductLookupItem;

namespace OrderPro.Modules.Ordering.Application.Carts;

internal static class CartLookups
{
    public static async Task<(
        IReadOnlyDictionary<Guid, CatalogProductLookupItem> Products,
        IReadOnlyDictionary<Guid, VendorBranchLookupItem> Branches)> LoadAsync(
        ICatalogProductDirectoryApi catalog,
        IPricingVendorDirectoryApi pricing,
        IEnumerable<Guid> productIds,
        IEnumerable<Guid> vendorBranchIds,
        CancellationToken cancellationToken)
    {
        Guid[] productsToLoad = [.. productIds.Where(id => id != Guid.Empty).Distinct()];
        Guid[] branchesToLoad = [.. vendorBranchIds.Where(id => id != Guid.Empty).Distinct()];

        IReadOnlyDictionary<Guid, CatalogProductLookupItem> products =
            productsToLoad.Length == 0
                ? new Dictionary<Guid, CatalogProductLookupItem>()
                : (await catalog.LookupProductDisplaysAsync(productsToLoad, cancellationToken))
                    .Where(item => item.Id != Guid.Empty)
                    .GroupBy(item => item.Id)
                    .ToDictionary(
                        group => group.Key,
                        group =>
                        {
                            CatalogProductDisplayLookup item = group.First();
                            return new CatalogProductLookupItem(
                                item.Id,
                                item.Name,
                                item.Sku,
                                item.Unit,
                                item.DisplayUnit);
                        });

        IReadOnlyDictionary<Guid, VendorBranchLookupItem> branches =
            branchesToLoad.Length == 0
                ? new Dictionary<Guid, VendorBranchLookupItem>()
                : (await pricing.LookupVendorBranchesAsync(branchesToLoad, cancellationToken))
                    .Where(item => item.Id != Guid.Empty)
                    .GroupBy(item => item.Id)
                    .ToDictionary(
                        group => group.Key,
                        group =>
                        {
                            PricingVendorBranchLookup item = group.First();
                            return new VendorBranchLookupItem(
                                item.Id,
                                item.Name,
                                item.VendorId,
                                item.VendorName,
                                item.IsActive);
                        });

        return (products, branches);
    }
}
