using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Pricing.PublicApi;

public interface IPricingAvailabilityApi
{
    Task<IReadOnlyList<PricingProductVendorOwner>> GetActiveVendorOwnersAsync(
        IReadOnlyCollection<Guid> productIds,
        CancellationToken cancellationToken = default) =>
        throw new NotSupportedException();

    Task<IReadOnlyList<Guid>> GetActiveProductIdsForBranchesAsync(
        IReadOnlyCollection<Guid> vendorBranchIds,
        IReadOnlyCollection<Guid> productIds,
        CancellationToken cancellationToken = default);

    async Task<IReadOnlyList<Guid>> GetActiveProductIdsForBranchesAsync(
        IReadOnlyCollection<Guid> vendorBranchIds,
        Guid? vendorId,
        IReadOnlyCollection<Guid>? productIds,
        CancellationToken cancellationToken = default) =>
        [.. (await GetActiveBranchProductsAsync(vendorBranchIds, cancellationToken))
            .Where(item => (vendorId is null || item.VendorId == vendorId)
                && (productIds is null || productIds.Contains(item.ProductId)))
            .Select(item => item.ProductId).Distinct()];

    Task<IReadOnlyList<Guid>> GetActiveProductIdsForVendorAsync(
        Guid vendorId,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<PricingActiveBranchProduct>> GetActiveVendorOffersAsync(
        Guid vendorId,
        IReadOnlyCollection<Guid> productIds,
        CancellationToken cancellationToken = default);

    Task<PricingBranchProductIdsLookup> GetActiveProductIdsForBranchAsync(
        Guid vendorBranchId,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<PricingActiveBranchProduct>> GetActiveBranchProductsAsync(
        IReadOnlyCollection<Guid> vendorBranchIds,
        CancellationToken cancellationToken = default);

    Task<PricingActiveBranchProduct?> GetActiveBranchProductAsync(
        Guid vendorProductId,
        IReadOnlyCollection<Guid> vendorBranchIds,
        CancellationToken cancellationToken = default) =>
        throw new NotSupportedException();

    Task<IReadOnlyList<PricingActiveBranchProduct>> GetActiveBranchProductsAsync(
        IReadOnlyCollection<Guid> vendorBranchIds,
        IReadOnlyCollection<Guid> productIds,
        CancellationToken cancellationToken = default);

    Task<Result<PricingVendorBranchMethodRestrictions>> GetVendorBranchMethodRestrictionsAsync(
        Guid vendorBranchId,
        CancellationToken cancellationToken = default) =>
        throw new NotSupportedException();

    Task<Result<IReadOnlyList<PricingSupplyOffer>>> ResolveActiveSupplyPairsAsync(
        IReadOnlyList<PricingSupplyPair> pairs,
        CancellationToken cancellationToken = default) =>
        Task.FromResult(Result.Failure<IReadOnlyList<PricingSupplyOffer>>(
            Error.Problem("Pricing.SupplyPairsUnavailable", "عرضه زوج محصول و شعبه در دسترس نیست.")));
}