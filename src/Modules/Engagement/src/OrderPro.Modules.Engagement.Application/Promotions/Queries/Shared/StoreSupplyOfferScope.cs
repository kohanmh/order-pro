using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Catalog.PublicApi;
using OrderPro.Modules.Customers.PublicApi;
using OrderPro.Modules.Pricing.PublicApi;

namespace OrderPro.Modules.Engagement.Application.Promotions.Queries.Shared;

internal static class StoreSupplyOfferScope
{
    public static async Task<Result<IReadOnlyList<PricingSupplyOffer>>> ResolveActiveAsync(
        ICustomerDirectoryApi customerApi,
        ICatalogProductDirectoryApi catalogApi,
        IPricingAvailabilityApi pricingApi,
        Guid storeId,
        IReadOnlyCollection<Guid>? productIds,
        IReadOnlyCollection<Guid>? vendorIds,
        Guid? narrowedBranchId,
        CancellationToken cancellationToken)
    {
        Result<IReadOnlyList<CustomerStoreVendorBranch>> mappings =
            await customerApi.GetStoreVendorBranchesAsync(storeId, cancellationToken);
        if (mappings.IsFailure)
        {
            return Result.Failure<IReadOnlyList<PricingSupplyOffer>>(mappings.Error);
        }

        CustomerStoreVendorBranch[] branches =
        [
            .. mappings.Value.Where(branch =>
                branch.VendorBranchId != Guid.Empty && branch.VendorId != Guid.Empty)
        ];
        if (narrowedBranchId is Guid branchId && branchId != Guid.Empty)
        {
            branches = [.. branches.Where(branch => branch.VendorBranchId == branchId)];
        }

        if (branches.Length == 0)
        {
            return Result.Success<IReadOnlyList<PricingSupplyOffer>>([]);
        }

        if (branches.GroupBy(branch => branch.VendorId).Any(group => group.Skip(1).Any()))
        {
            return Result.Failure<IReadOnlyList<PricingSupplyOffer>>(
                Error.Problem(
                    "Engagement.OrderableBranchAmbiguous",
                    "برای یک تامین کننده بیش از یک شعبه به این فروشگاه متصل است."));
        }

        Dictionary<Guid, Guid> branchByVendor = branches.ToDictionary(branch => branch.VendorId, branch => branch.VendorBranchId);
        Guid[] scopedVendors = vendorIds is null
            ? [.. branchByVendor.Keys]
            : [.. vendorIds.Where(branchByVendor.ContainsKey).Distinct()];
        if (scopedVendors.Length == 0)
        {
            return Result.Success<IReadOnlyList<PricingSupplyOffer>>([]);
        }

        Result<IReadOnlyList<CatalogProductLookupItem>> owners;
        if (productIds is null)
        {
            owners = await catalogApi.LookupActiveOwnedProductsAsync(scopedVendors, cancellationToken);
        }
        else
        {
            Guid[] ids = [.. productIds.Where(id => id != Guid.Empty).Distinct()];
            if (ids.Length == 0)
            {
                return Result.Success<IReadOnlyList<PricingSupplyOffer>>([]);
            }

            owners = await catalogApi.LookupProductsResultAsync(ids, cancellationToken);
        }

        if (owners.IsFailure)
        {
            return Result.Failure<IReadOnlyList<PricingSupplyOffer>>(owners.Error);
        }

        HashSet<Guid> vendorFilter = [.. scopedVendors];
        PricingSupplyPair[] pairs =
        [
            .. owners.Value
                .Where(item => item.IsActive
                    && item.VendorId is Guid ownerId
                    && ownerId != Guid.Empty
                    && vendorFilter.Contains(ownerId)
                    && branchByVendor.ContainsKey(ownerId))
                .Select(item =>
                {
                    Guid ownerId = item.VendorId.GetValueOrDefault();
                    return new PricingSupplyPair(item.Id, branchByVendor[ownerId], ownerId);
                })
        ];
        if (pairs.Length == 0)
        {
            return Result.Success<IReadOnlyList<PricingSupplyOffer>>([]);
        }

        Result<IReadOnlyList<PricingSupplyOffer>> offers =
            await pricingApi.ResolveActiveSupplyPairsAsync(pairs, cancellationToken);
        if (offers.IsFailure)
        {
            return Result.Failure<IReadOnlyList<PricingSupplyOffer>>(offers.Error);
        }

        var pairKeys = pairs
            .Select(pair => (pair.ProductId, pair.VendorBranchId, pair.VendorId))
            .ToHashSet();
        PricingSupplyOffer[] active =
        [
            .. offers.Value.Where(offer =>
                offer.Status == "active"
                && offer.VendorProductId != Guid.Empty
                && pairKeys.Contains((offer.ProductId, offer.VendorBranchId, offer.VendorId)))
        ];
        return active;
    }
}
