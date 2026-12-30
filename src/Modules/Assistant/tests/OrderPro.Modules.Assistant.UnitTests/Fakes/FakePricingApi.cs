using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Pricing.PublicApi;

namespace OrderPro.Modules.Assistant.UnitTests.Fakes;

internal sealed class FakePricingApi(Func<Guid, Guid>? branchForProduct = null, Guid? defaultBranchId = null) : IPricingQueryApi, IPricingImportApi
{
    private readonly Guid _defaultBranch = defaultBranchId ?? Guid.Parse("eeeeeeee-eeee-eeee-eeee-eeeeeeeeeeee");

    public Func<Guid, Guid?>? VendorProductFor { get; init; }

    public HashSet<Guid> MissingVendorProductIds { get; init; } = [];

    /// <summary>Optional sell price by (productId, quantity). Default is 1.</summary>
    public Func<Guid, int, decimal>? SellPriceFor { get; init; }

    public List<(Guid ProductId, int Quantity)> ResolveCalls { get; } = [];

    public List<int> ResolveBatchSizes { get; } = [];

    public Task<Result<IReadOnlyList<PricingResolvedProductOffer>>> ResolveProductOffersAsync(
        Guid customerId,
        Guid storeId,
        IReadOnlyList<PricingProductOfferLine> lines,
        string accessToken,
        Guid userId = default,
        bool isVisitorSession = false,
        CancellationToken cancellationToken = default)
    {
        ResolveBatchSizes.Add(lines.Count);
        foreach (PricingProductOfferLine line in lines)
        {
            ResolveCalls.Add((line.ProductId, line.Quantity));
        }

        IReadOnlyList<PricingResolvedProductOffer> resolved =
        [
            .. lines.Select(line =>
            {
                Guid branch = branchForProduct?.Invoke(line.ProductId) ?? _defaultBranch;
                Guid vendorProductId = MissingVendorProductIds.Contains(line.ProductId)
                    ? Guid.Empty
                    : VendorProductFor?.Invoke(line.ProductId) ?? Guid.NewGuid();
                decimal sell = SellPriceFor?.Invoke(line.ProductId, line.Quantity) ?? 1m;
                return new PricingResolvedProductOffer(
                    line.ProductId,
                    line.Quantity,
                    Offer(line.ProductId, vendorProductId, branch, sell),
                    null);
            })
        ];
        return Task.FromResult(Result.Success(resolved));
    }

    public Task<ImportPricingVendorProductsResponse> ImportVendorProductsAsync(
        ImportPricingVendorProductsRequest request,
        CancellationToken cancellationToken = default) =>
        throw new NotSupportedException();

    public Task<ImportPricingVendorPricesResponse> ImportVendorPricesAsync(
        ImportPricingVendorPricesRequest request,
        CancellationToken cancellationToken = default) =>
        throw new NotSupportedException();

    public Task<IReadOnlyList<PricingVendorListPrice>> GetVendorListPricesAsync(
        IReadOnlyList<PricingVendorListPriceItem> items,
        Guid? vendorId = null,
        Guid? customerId = null,
        Guid? storeId = null,
        Guid userId = default,
        bool isVisitorSession = false,
        CancellationToken cancellationToken = default) =>
        throw new NotSupportedException();

    public Task<IReadOnlyList<PricingVendorListPrice>> GetVendorListPricesAsync(
        IReadOnlyList<PricingVendorListPriceItem> items,
        Guid? vendorId,
        Guid? customerId,
        Guid? storeId,
        IReadOnlyCollection<Guid> allowedVendorBranchIds,
        Guid userId = default,
        bool isVisitorSession = false,
        CancellationToken cancellationToken = default) =>
        throw new NotSupportedException();

    public Task<IReadOnlyList<Guid>> GetActiveProductIdsForBranchesAsync(
        IReadOnlyCollection<Guid> vendorBranchIds,
        IReadOnlyCollection<Guid> productIds,
        CancellationToken cancellationToken = default) =>
        throw new NotSupportedException();

    public Task<IReadOnlyList<Guid>> GetActiveProductIdsForVendorAsync(
        Guid vendorId,
        CancellationToken cancellationToken = default) =>
        throw new NotSupportedException();

    public Task<IReadOnlyList<PricingActiveBranchProduct>> GetActiveVendorOffersAsync(
        Guid vendorId,
        IReadOnlyCollection<Guid> productIds,
        CancellationToken cancellationToken = default) =>
        throw new NotSupportedException();

    public Task<PricingBranchProductIdsLookup> GetActiveProductIdsForBranchAsync(
        Guid vendorBranchId,
        CancellationToken cancellationToken = default) =>
        throw new NotSupportedException();

    public Task<IReadOnlyList<PricingActiveBranchProduct>> GetActiveBranchProductsAsync(
        IReadOnlyCollection<Guid> vendorBranchIds,
        CancellationToken cancellationToken = default) =>
        throw new NotSupportedException();

    public Task<IReadOnlyList<PricingActiveBranchProduct>> GetActiveBranchProductsAsync(
        IReadOnlyCollection<Guid> vendorBranchIds,
        IReadOnlyCollection<Guid> productIds,
        CancellationToken cancellationToken = default) =>
        throw new NotSupportedException();

    public Task<IReadOnlyList<VendorLookup>> GetVendorsAsync(CancellationToken cancellationToken = default) =>
        throw new NotSupportedException();

    private static PricingVerifiedOffer Offer(
        Guid productId,
        Guid vendorProductId,
        Guid vendorBranchId,
        decimal sellPrice) =>
        new(
            vendorProductId,
            productId,
            Guid.NewGuid(),
            vendorBranchId,
            Guid.NewGuid(),
            sellPrice,
            0m,
            "test",
            "test",
            "vendor",
            "IRR",
            DateTime.UtcNow,
            DateTime.UtcNow,
            null,
            null,
            null,
            null);
}
