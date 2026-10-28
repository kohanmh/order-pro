using OrderPro.Modules.Ordering.Application.Abstractions.Catalog;
using OrderPro.Modules.Ordering.Application.Abstractions.Pricing;

namespace OrderPro.Modules.Ordering.Application.Carts;

internal static class CartLookups
{
    public static async Task<(
        IReadOnlyDictionary<Guid, CatalogProductLookupItem> Products,
        IReadOnlyDictionary<Guid, VendorBranchLookupItem> Branches)> LoadAsync(
        ICatalogProductLookupClient catalog,
        IVendorBranchLookupClient vendorBranches,
        IEnumerable<Guid> productIds,
        IEnumerable<Guid> vendorBranchIds,
        string bearer,
        CancellationToken cancellationToken)
    {
        IReadOnlyDictionary<Guid, CatalogProductLookupItem> products = await catalog.GetByIdsAsync(
            productIds.Where(id => id != Guid.Empty).Distinct().ToArray(),
            bearer,
            cancellationToken);
        IReadOnlyDictionary<Guid, VendorBranchLookupItem> branches = await vendorBranches.GetByIdsAsync(
            vendorBranchIds.Where(id => id != Guid.Empty).Distinct().ToArray(),
            bearer,
            cancellationToken);
        return (products, branches);
    }
}
