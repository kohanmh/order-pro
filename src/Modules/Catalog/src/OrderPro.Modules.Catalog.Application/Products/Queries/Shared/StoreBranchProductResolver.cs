using OrderPro.Modules.Catalog.Domain.Products;
using OrderPro.Modules.Catalog.PublicApi;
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
    IReadOnlyList<StoreProductOffer> Offers,
    IReadOnlyList<StoreSupplyDecision>? Decisions = null)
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
        StoreSupplyDecision[] decisions =
        [
            .. (Decisions ?? []).Where(decision =>
                decision.VendorId is Guid vendorId && vendorIds.Contains(vendorId))
        ];
        return new StoreProductScope(
            [.. offers.Select(offer => offer.ProductId).Distinct()], branches, offers, decisions);
    }
}

internal static class StoreBranchProductResolver
{
    public static async Task<Result<Guid[]>> EligibleProductIdsAsync(
        ICustomerDirectoryApi customerApi,
        IPricingAvailabilityApi pricingApi,
        ICatalogProductDirectoryApi catalogApi,
        Guid storeId,
        Guid? vendorId,
        Guid? allowedVendorBranchId,
        IReadOnlyCollection<Guid>? candidateProductIds,
        IReadOnlySet<Guid>? visitorProductIds,
        CancellationToken cancellationToken)
    {
        Result<StoreProductScope> scope = await ResolveAsync(
            customerApi,
            pricingApi,
            catalogApi,
            storeId,
            vendorId,
            allowedVendorBranchId,
            candidateProductIds,
            visitorProductIds,
            cancellationToken);
        return scope.IsFailure
            ? Result.Failure<Guid[]>(scope.Error)
            : scope.Value.ProductIds;
    }

    public static Task<Result<StoreProductScope>> ResolveAsync(
        ICustomerDirectoryApi customerApi,
        IPricingAvailabilityApi pricingApi,
        ICatalogProductDirectoryApi catalogApi,
        Guid storeId,
        Guid? vendorId,
        CancellationToken cancellationToken) =>
        ResolveAsync(
            customerApi,
            pricingApi,
            catalogApi,
            storeId,
            vendorId,
            allowedVendorBranchId: null,
            productIds: null,
            visitorProductIds: null,
            cancellationToken);

    public static async Task<Result<StoreProductScope>> ResolveAsync(
        ICustomerDirectoryApi customerApi,
        IPricingAvailabilityApi pricingApi,
        ICatalogProductDirectoryApi catalogApi,
        Guid storeId,
        Guid? vendorId,
        Guid? allowedVendorBranchId,
        IReadOnlyCollection<Guid>? productIds,
        IReadOnlySet<Guid>? visitorProductIds,
        CancellationToken cancellationToken)
    {
        Result<IReadOnlyList<CustomerStoreVendorBranch>> mappings =
            await customerApi.GetStoreVendorBranchesAsync(storeId, cancellationToken);
        if (mappings.IsFailure)
        {
            return Result.Failure<StoreProductScope>(ProductErrors.SupplyScopeUnavailable);
        }

        CustomerStoreVendorBranch[] branches =
        [
            .. mappings.Value.Where(branch =>
                branch.VendorBranchId != Guid.Empty && branch.VendorId != Guid.Empty)
        ];
        if (allowedVendorBranchId is Guid visitorBranchId)
        {
            branches = [.. branches.Where(branch => branch.VendorBranchId == visitorBranchId)];
        }

        if (branches.Length == 0)
        {
            return StoreProductScope.Empty;
        }

        if (branches.GroupBy(branch => branch.VendorId).Any(group => group.Skip(1).Any()))
        {
            return Result.Failure<StoreProductScope>(ProductErrors.SupplyScopeUnavailable);
        }

        Dictionary<Guid, Guid> branchByVendor = branches.ToDictionary(branch => branch.VendorId, branch => branch.VendorBranchId);
        Guid[] scopedVendorIds = vendorId is Guid selectedVendor && selectedVendor != Guid.Empty
            ? [.. branchByVendor.Keys.Where(id => id == selectedVendor)]
            : [.. branchByVendor.Keys];
        if (scopedVendorIds.Length == 0)
        {
            return StoreProductScope.Empty;
        }

        Result<IReadOnlyList<CatalogProductLookupItem>> owners = await LoadOwnersAsync(
            catalogApi,
            productIds,
            visitorProductIds,
            scopedVendorIds,
            cancellationToken);
        if (owners.IsFailure)
        {
            return Result.Failure<StoreProductScope>(ProductErrors.SupplyScopeUnavailable);
        }

        List<StoreSupplyDecision> decisions = [];
        List<PricingSupplyPair> pairs = [];
        foreach (CatalogProductLookupItem product in owners.Value)
        {
            if (visitorProductIds is not null && !visitorProductIds.Contains(product.Id))
            {
                decisions.Add(Hidden(product.Id, "visitor_product_access_denied"));
                continue;
            }

            if (!product.IsActive)
            {
                decisions.Add(Hidden(product.Id, "product_inactive"));
                continue;
            }

            if (product.VendorId is not Guid ownerId || ownerId == Guid.Empty)
            {
                decisions.Add(Hidden(product.Id, "product_owner_missing"));
                continue;
            }

            if (vendorId is Guid filterVendor && filterVendor != Guid.Empty && ownerId != filterVendor)
            {
                decisions.Add(Hidden(product.Id, "no_store_vendor_branch"));
                continue;
            }

            if (!branchByVendor.TryGetValue(ownerId, out Guid branchId))
            {
                decisions.Add(Hidden(product.Id, "no_store_vendor_branch"));
                continue;
            }

            pairs.Add(new PricingSupplyPair(product.Id, branchId, ownerId));
        }

        if (productIds is not null)
        {
            HashSet<Guid> seen = [.. owners.Value.Select(product => product.Id)];
            foreach (Guid requestedId in productIds.Where(id => id != Guid.Empty).Distinct())
            {
                if (!seen.Contains(requestedId))
                {
                    decisions.Add(Hidden(requestedId, "product_owner_missing"));
                }
            }
        }

        if (pairs.Count == 0)
        {
            return new StoreProductScope([], [], [], decisions);
        }

        Result<IReadOnlyList<PricingSupplyOffer>> resolved =
            await pricingApi.ResolveActiveSupplyPairsAsync(pairs, cancellationToken);
        if (resolved.IsFailure)
        {
            return Result.Failure<StoreProductScope>(ProductErrors.SupplyScopeUnavailable);
        }

        var offerByProduct = resolved.Value
            .GroupBy(offer => offer.ProductId)
            .ToDictionary(group => group.Key, group => group.ToArray());
        List<StoreProductOffer> visibleOffers = [];
        var ownerById = owners.Value.ToDictionary(product => product.Id);
        foreach (PricingSupplyPair pair in pairs)
        {
            ownerById.TryGetValue(pair.ProductId, out CatalogProductLookupItem? owner);
            if (!offerByProduct.TryGetValue(pair.ProductId, out PricingSupplyOffer[]? found)
                || found.Length != 1
                || found[0].Status == "ambiguous")
            {
                decisions.Add(Hidden(pair.ProductId, "offer_ambiguous", pair.VendorId, pair.VendorBranchId));
                continue;
            }

            PricingSupplyOffer offer = found[0];
            if (offer.Status != "active"
                || offer.VendorProductId == Guid.Empty
                || offer.VendorId != pair.VendorId
                || offer.VendorBranchId != pair.VendorBranchId)
            {
                decisions.Add(Hidden(pair.ProductId, "offer_unavailable", pair.VendorId, pair.VendorBranchId));
                continue;
            }

            decisions.Add(new StoreSupplyDecision(
                pair.ProductId,
                IsVisible: true,
                IsPurchasable: true,
                "visible",
                pair.VendorId,
                pair.VendorBranchId,
                offer.VendorProductId,
                offer.MinimumQuantity ?? owner?.MinOrderQuantity,
                owner?.MaxOrderQuantity,
                owner?.PackSize));
            visibleOffers.Add(new StoreProductOffer(
                pair.VendorId,
                pair.VendorBranchId,
                pair.ProductId,
                offer.VendorProductId,
                offer.MinimumQuantity));
        }

        StoreBranchProducts[] scopedBranches =
        [
            .. visibleOffers
                .GroupBy(offer => offer.VendorBranchId)
                .Select(group => new StoreBranchProducts(
                    group.Key,
                    [.. group.Select(offer => offer.ProductId).Distinct()]))
        ];
        return new StoreProductScope(
            [.. visibleOffers.Select(offer => offer.ProductId).Distinct()],
            scopedBranches,
            visibleOffers,
            decisions);
    }

    private static async Task<Result<IReadOnlyList<CatalogProductLookupItem>>> LoadOwnersAsync(
        ICatalogProductDirectoryApi catalogApi,
        IReadOnlyCollection<Guid>? productIds,
        IReadOnlySet<Guid>? visitorProductIds,
        IReadOnlyCollection<Guid> vendorIds,
        CancellationToken cancellationToken)
    {
        if (productIds is null && visitorProductIds is null)
        {
            return await catalogApi.LookupActiveOwnedProductsAsync(vendorIds, cancellationToken);
        }

        Guid[] ids = productIds is null
            ? [.. visitorProductIds!]
            : [.. productIds.Where(id => id != Guid.Empty).Distinct()];
        if (visitorProductIds is not null && productIds is not null)
        {
            ids = [.. ids.Where(visitorProductIds.Contains)];
        }

        if (ids.Length == 0)
        {
            return Result.Success<IReadOnlyList<CatalogProductLookupItem>>([]);
        }

        return await catalogApi.LookupProductsResultAsync(ids, cancellationToken);
    }

    private static StoreSupplyDecision Hidden(
        Guid productId,
        string reason,
        Guid? vendorId = null,
        Guid? vendorBranchId = null) =>
        new(productId, false, false, reason, vendorId, vendorBranchId, null, null, null, null);
}
