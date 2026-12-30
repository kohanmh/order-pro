using OrderPro.Modules.Catalog.Application.Products.Queries.GetProducts;
using OrderPro.Modules.Customers.PublicApi;
using OrderPro.Modules.Pricing.PublicApi;

namespace OrderPro.Modules.Catalog.Application.Products.Queries.Shared;

internal static class CatalogVendorPreview
{
    public static bool CanShow(Guid? visitorBranchId, IReadOnlySet<Guid>? visitorProductIds) =>
        visitorBranchId is null && visitorProductIds is null;

    public static async Task<IReadOnlyDictionary<Guid, ProductAccessRequestState>> AccessStatesAsync(
        ICustomerStoreAccessApi customerApi,
        ICustomerDirectoryApi customerDirectory,
        IPricingVendorDirectoryApi pricingApi,
        CatalogStorefrontContext storefront,
        IEnumerable<Guid> vendorIds,
        CancellationToken cancellationToken)
    {
        Guid[] vendors = [.. vendorIds.Distinct()];
        var states = new Dictionary<Guid, ProductAccessRequestState>(vendors.Length);
        if (vendors.Length == 0)
        {
            return states;
        }

        IReadOnlyList<Guid> assigned = await customerDirectory.GetAssignedVendorIdsForStoreAsync(
            storefront.StoreId, cancellationToken);
        var assignedIds = assigned.ToHashSet();
        IReadOnlyList<Guid> activeVendors = await pricingApi.GetActiveVendorIdsAsync(vendors, cancellationToken);
        var activeVendorIds = activeVendors.ToHashSet();
        foreach (Guid vendor in vendors)
        {
            if (assignedIds.Contains(vendor) && activeVendorIds.Contains(vendor))
            {
                states[vendor] = ProductAccessRequestState.Active;
                continue;
            }

            VendorBranchAccessRequestStatus? status = await customerApi.GetLatestVendorBranchAccessRequestStatusAsync(
                storefront.StoreId, storefront.CustomerId, vendor, cancellationToken);
            states[vendor] = status == VendorBranchAccessRequestStatus.Pending
                ? ProductAccessRequestState.ActivationPending
                : ProductAccessRequestState.ActivationRequired;
        }

        return states;
    }

    public static ProductCardResponse Card(ProductCardResponse card, Guid vendorId) => card with
    {
        ListedVendorId = vendorId,
        ListedPriceSource = StorefrontPriceSources.CatalogBasePrice,
        InStock = false
    };
}
