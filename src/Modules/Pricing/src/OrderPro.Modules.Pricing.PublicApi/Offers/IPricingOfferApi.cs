using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Pricing.PublicApi;

public interface IPricingOfferApi
{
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

    Task<Result<IReadOnlyList<PricingVerifiedOffer>>> ResolveVerifiedOffersAsync(
        Guid customerId,
        Guid storeId,
        IReadOnlyList<PricingVerifiedOfferRequest> items,
        string accessToken,
        Guid userId = default,
        bool isVisitorSession = false,
        CancellationToken cancellationToken = default) =>
        throw new NotSupportedException();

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
}