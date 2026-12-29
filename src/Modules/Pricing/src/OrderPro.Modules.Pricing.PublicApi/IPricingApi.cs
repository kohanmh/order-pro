using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Pricing.PublicApi;

public sealed record PricingActiveBranchProduct(
    Guid VendorId,
    Guid VendorBranchId,
    Guid ProductId,
    Guid VendorProductId = default,
    int? MinimumQuantity = null);

public sealed record PricingBranchProductIdsLookup(
    bool IsAvailable,
    IReadOnlyList<Guid> ProductIds);

public sealed record PricingProductVendorOwner(Guid ProductId, Guid VendorId);

public sealed record VendorLookup(Guid Id, string Code, string Name, bool IsActive);

public interface IPricingApi
{
    Task<Result<IReadOnlyList<PricingCoverageMatch>>> MatchCoverageAsync(
        decimal longitude, decimal latitude, CancellationToken cancellationToken = default) =>
        Task.FromResult(Result.Failure<IReadOnlyList<PricingCoverageMatch>>(
            Error.Problem("Coverage.Unavailable", "پوشش شعب در دسترس نیست.")));
    Task<IReadOnlyList<Guid>> GetActiveVendorIdsAsync(
        IReadOnlyCollection<Guid> vendorIds,
        CancellationToken cancellationToken = default) =>
        throw new NotSupportedException();

    Task<IReadOnlyList<PricingProductVendorOwner>> GetActiveVendorOwnersAsync(
        IReadOnlyCollection<Guid> productIds,
        CancellationToken cancellationToken = default) =>
        throw new NotSupportedException();
    Task<Result<IReadOnlyList<PricingResolvedProductOffer>>> ResolveProductOffersAsync(
        Guid customerId,
        Guid storeId,
        IReadOnlyList<PricingProductOfferLine> lines,
        string accessToken,
        Guid userId = default,
        bool isVisitorSession = false,
        CancellationToken cancellationToken = default) =>
        throw new NotSupportedException();

    Task<Result<PricingVerifiedOffer>> ResolveVerifiedOfferAsync(
        Guid vendorProductId,
        int quantity,
        Guid customerId,
        Guid? storeId,
        string accessToken,
        Guid userId = default,
        bool isVisitorSession = false,
        CancellationToken cancellationToken = default) =>
        throw new NotSupportedException();

    /// <summary>
    /// In-process batch verified offers for checkout (same contract as HTTP /pricing/verified-offer-quotes).
    /// </summary>
    Task<Result<IReadOnlyList<PricingVerifiedOffer>>> ResolveVerifiedOffersAsync(
        Guid customerId,
        Guid storeId,
        IReadOnlyList<PricingVerifiedOfferRequest> items,
        string accessToken,
        Guid userId = default,
        bool isVisitorSession = false,
        CancellationToken cancellationToken = default) =>
        throw new NotSupportedException();

    // The branch was selected from the server-validated orderable scope by
    // ResolveProductOffersAsync in the same cart operation.
    Task<Result<PricingVerifiedOffer>> ResolveSelectedOfferForCartAsync(
        PricingVerifiedOffer selectedOffer,
        int quantity,
        Guid customerId,
        Guid storeId,
        string accessToken,
        Guid userId = default,
        bool isVisitorSession = false,
        CancellationToken cancellationToken = default) =>
        throw new NotSupportedException();

    Task<ImportPricingVendorProductsResponse> ImportVendorProductsAsync(
        ImportPricingVendorProductsRequest request,
        CancellationToken cancellationToken = default);

    Task<ImportPricingVendorPricesResponse> ImportVendorPricesAsync(
        ImportPricingVendorPricesRequest request,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<PricingVendorListPrice>> GetVendorListPricesAsync(
        IReadOnlyList<PricingVendorListPriceItem> items,
        Guid? vendorId = null,
        Guid? customerId = null,
        Guid? storeId = null,
        Guid userId = default,
        bool isVisitorSession = false,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<PricingVendorListPrice>> GetVendorListPricesAsync(
        IReadOnlyList<PricingVendorListPriceItem> items,
        Guid? vendorId,
        Guid? customerId,
        Guid? storeId,
        IReadOnlyCollection<Guid> allowedVendorBranchIds,
        Guid userId = default,
        bool isVisitorSession = false,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<PricingVendorListPrice>> GetSelectedVendorListPricesAsync(
        IReadOnlyList<PricingSelectedVendorOffer> offers,
        Guid customerId,
        Guid storeId,
        Guid userId = default,
        bool isVisitorSession = false,
        CancellationToken cancellationToken = default) =>
        GetVendorListPricesAsync(
            [.. offers.Select(offer => new PricingVendorListPriceItem(offer.ProductId, offer.Quantity)).Distinct()],
            vendorId: null,
            customerId,
            storeId,
            [.. offers.Select(offer => offer.VendorBranchId).Distinct()],
            userId,
            isVisitorSession,
            cancellationToken);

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

    /// <summary>
    /// Resolves active offers for exact product, branch, and vendor triples.
    /// </summary>
    Task<Result<IReadOnlyList<PricingSupplyOffer>>> ResolveActiveSupplyPairsAsync(
        IReadOnlyList<PricingSupplyPair> pairs,
        CancellationToken cancellationToken = default) =>
        Task.FromResult(Result.Failure<IReadOnlyList<PricingSupplyOffer>>(
            Error.Problem("Pricing.SupplyPairsUnavailable", "عرضه زوج محصول و شعبه در دسترس نیست.")));

    Task<IReadOnlyList<PricingVendorBranchLookup>> LookupVendorBranchesAsync(
        IReadOnlyCollection<Guid> vendorBranchIds,
        CancellationToken cancellationToken = default) =>
        throw new NotSupportedException();

    Task<IReadOnlyList<Guid>> SearchVendorBranchIdsAsync(
        string searchTerm,
        CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<Guid>>([]);

    Task<IReadOnlyList<PricingVendorProfile>> LookupVendorProfilesAsync(
        IReadOnlyCollection<Guid> vendorIds,
        CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<PricingVendorProfile>>([]);

    Task<Result<PricingVendorBranchMethodRestrictions>> GetVendorBranchMethodRestrictionsAsync(
        Guid vendorBranchId,
        CancellationToken cancellationToken = default) =>
        throw new NotSupportedException();

    Task<IReadOnlyList<VendorLookup>> GetVendorsAsync(CancellationToken cancellationToken = default);
}
