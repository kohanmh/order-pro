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

public interface IPricingApi
{
    Task<Result<IReadOnlyList<PricingResolvedProductOffer>>> ResolveProductOffersAsync(
        Guid customerId,
        Guid storeId,
        IReadOnlyList<PricingProductOfferLine> lines,
        string accessToken,
        CancellationToken cancellationToken = default) =>
        throw new NotSupportedException();

    Task<Result<PricingVerifiedOffer>> ResolveVerifiedOfferAsync(
        Guid vendorProductId,
        int quantity,
        Guid customerId,
        Guid? storeId,
        string accessToken,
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
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<PricingVendorListPrice>> GetVendorListPricesAsync(
        IReadOnlyList<PricingVendorListPriceItem> items,
        Guid? vendorId,
        Guid? customerId,
        Guid? storeId,
        IReadOnlyCollection<Guid> allowedVendorBranchIds,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<PricingVendorListPrice>> GetSelectedVendorListPricesAsync(
        IReadOnlyList<PricingSelectedVendorOffer> offers,
        Guid customerId,
        Guid storeId,
        CancellationToken cancellationToken = default) =>
        GetVendorListPricesAsync(
            [.. offers.Select(offer => new PricingVendorListPriceItem(offer.ProductId, offer.Quantity)).Distinct()],
            vendorId: null,
            customerId,
            storeId,
            [.. offers.Select(offer => offer.VendorBranchId).Distinct()],
            cancellationToken);

    Task<IReadOnlyList<Guid>> GetActiveProductIdsForBranchesAsync(
        IReadOnlyCollection<Guid> vendorBranchIds,
        IReadOnlyCollection<Guid> productIds,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<Guid>> GetActiveProductIdsForVendorAsync(
        Guid vendorId,
        CancellationToken cancellationToken = default);

    Task<PricingBranchProductIdsLookup> GetActiveProductIdsForBranchAsync(
        Guid vendorBranchId,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<PricingActiveBranchProduct>> GetActiveBranchProductsAsync(
        IReadOnlyCollection<Guid> vendorBranchIds,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<PricingActiveBranchProduct>> GetActiveBranchProductsAsync(
        IReadOnlyCollection<Guid> vendorBranchIds,
        IReadOnlyCollection<Guid> productIds,
        CancellationToken cancellationToken = default);
}
