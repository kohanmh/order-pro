using System.Data.Common;
using System.Text.Json;
using Dapper;
using OrderPro.Modules.Catalog.Application.Products.Queries.GetProducts;
using OrderPro.Modules.Customers.PublicApi;
using OrderPro.Modules.Pricing.PublicApi;

namespace OrderPro.Modules.Catalog.Application.Products.Queries.Shared;

internal static class CatalogVendorPreview
{
    public static bool CanShow(Guid? visitorBranchId, IReadOnlySet<Guid>? visitorProductIds) =>
        visitorBranchId is null && visitorProductIds is null;

    public static async Task<Guid[]> ResolveVendorIdsAsync(
        IPricingApi pricingApi,
        IReadOnlyCollection<Guid> selectedVendorIds,
        CancellationToken cancellationToken)
    {
        if (selectedVendorIds.Count > 0)
        {
            return [.. await pricingApi.GetActiveVendorIdsAsync(selectedVendorIds, cancellationToken)];
        }

        IReadOnlyList<VendorLookup> vendors = await pricingApi.GetVendorsAsync(cancellationToken);
        return [.. vendors.Where(vendor => vendor.IsActive).Select(vendor => vendor.Id)];
    }

    public static async Task<IReadOnlyDictionary<Guid, Guid>> LoadOwnersAsync(
        DbConnection connection,
        IReadOnlyCollection<Guid> productIds,
        IReadOnlyCollection<Guid> vendorIds,
        CancellationToken cancellationToken)
    {
        if (productIds.Count == 0)
        {
            return new Dictionary<Guid, Guid>();
        }

        const string sql = """
            SELECT p.Id, p.VendorID AS VendorId
            FROM [catalog].Products AS p
            WHERE p.IsActive = 1 AND p.Id IN @ProductIds AND p.VendorID IN (
                SELECT selected.Id FROM OPENJSON(@VendorIds) WITH (Id uniqueidentifier '$') AS selected
            );
            """;
        IEnumerable<ProductOwner> owners = await connection.QueryAsync<ProductOwner>(new CommandDefinition(
            sql, new { ProductIds = productIds, VendorIds = JsonSerializer.Serialize(vendorIds) },
            cancellationToken: cancellationToken));
        return owners.ToDictionary(row => row.Id, row => row.VendorId);
    }

    public static async Task<IReadOnlyDictionary<Guid, ProductAccessRequestState>> AccessStatesAsync(
        ICustomerApi customerApi,
        IPricingApi pricingApi,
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

        IReadOnlyList<Guid> assigned = await customerApi.GetAssignedVendorIdsForStoreAsync(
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

    private sealed record ProductOwner(Guid Id, Guid VendorId);
}
