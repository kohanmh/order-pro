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
