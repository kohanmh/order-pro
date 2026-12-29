using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Catalog.Application.Products.Queries.Shared;
using OrderPro.Modules.Catalog.PublicApi;
using OrderPro.Modules.Customers.PublicApi;
using OrderPro.Modules.Pricing.PublicApi;

namespace OrderPro.Modules.Catalog.UnitTests.CommerceBaseline;

public sealed class CommerceBaselineAllowedScopeTests
{
    [Fact]
    public async Task Visitor_scope_keeps_only_the_limited_branch_and_product()
    {
        var pricing = new ScopePricing();
        Result<Guid[]> eligible = await StoreBranchProductResolver.EligibleProductIdsAsync(
            new ScopeCustomers(),
            pricing,
            new ScopeCatalog(),
            CommerceBaselineFixtures.Store1,
            vendorId: null,
            CommerceBaselineFixtures.BranchA1,
            [CommerceBaselineFixtures.Product1, CommerceBaselineFixtures.Product2],
            new HashSet<Guid> { CommerceBaselineFixtures.Product1 },
            CancellationToken.None);

        Assert.True(eligible.IsSuccess);
        Assert.Equal([CommerceBaselineFixtures.Product1], eligible.Value);
    }

    [Fact]
    public async Task Unauthorized_visitor_branch_does_not_fall_back_to_another_store_branch()
    {
        Result<Guid[]> eligible = await StoreBranchProductResolver.EligibleProductIdsAsync(
            new ScopeCustomers(),
            new ScopePricing(),
            new ScopeCatalog(),
            CommerceBaselineFixtures.Store1,
            vendorId: null,
            CommerceBaselineFixtures.BranchA2Unauthorized,
            [CommerceBaselineFixtures.Product1],
            new HashSet<Guid> { CommerceBaselineFixtures.Product1 },
            CancellationToken.None);

        Assert.True(eligible.IsSuccess);
        Assert.Empty(eligible.Value);
    }

    [Fact]
    public async Task Product_without_an_active_offer_is_not_eligible()
    {
        Result<Guid[]> eligible = await StoreBranchProductResolver.EligibleProductIdsAsync(
            new ScopeCustomers(),
            new ScopePricing(),
            new ScopeCatalog(),
            CommerceBaselineFixtures.Store1,
            vendorId: null,
            allowedVendorBranchId: null,
            [CommerceBaselineFixtures.Product4NoOffer],
            visitorProductIds: null,
            CancellationToken.None);

        Assert.True(eligible.IsSuccess);
        Assert.Empty(eligible.Value);
    }

    [Fact]
    public async Task Store2_has_no_assigned_branch_for_the_baseline_customer_scope()
    {
        Result<Guid[]> eligible = await StoreBranchProductResolver.EligibleProductIdsAsync(
            new ScopeCustomers(),
            new ScopePricing(),
            new ScopeCatalog(),
            CommerceBaselineFixtures.Store2,
            vendorId: null,
            allowedVendorBranchId: null,
            [CommerceBaselineFixtures.Product1],
            visitorProductIds: null,
            CancellationToken.None);

        Assert.True(eligible.IsSuccess);
        Assert.Empty(eligible.Value);
    }

    [Fact]
    public void Forbidden_category_is_rejected_when_only_the_allowed_category_is_granted()
    {
        var allowed = new HashSet<Guid> { CommerceBaselineFixtures.AllowedCategory };

        Assert.True(UserCategoryScope.Allows(allowed, [CommerceBaselineFixtures.AllowedCategory]));
        Assert.False(UserCategoryScope.Allows(allowed, [CommerceBaselineFixtures.ForbiddenCategory]));
    }

    private sealed class ScopeCustomers : ICustomerApi
    {
        public Task<IReadOnlyList<Guid>> GetStoreVendorBranchIdsAsync(
            Guid storeId,
            CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<Guid>>(
                storeId == CommerceBaselineFixtures.Store1
                    ? [CommerceBaselineFixtures.BranchA1, CommerceBaselineFixtures.BranchB]
                    : []);

        public Task<Result<IReadOnlyList<CustomerStoreVendorBranch>>> GetStoreVendorBranchesAsync(
            Guid storeId,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(Result.Success<IReadOnlyList<CustomerStoreVendorBranch>>(
                storeId == CommerceBaselineFixtures.Store1
                    ?
                    [
                        new CustomerStoreVendorBranch(CommerceBaselineFixtures.BranchA1, CommerceBaselineFixtures.CompanyA),
                        new CustomerStoreVendorBranch(CommerceBaselineFixtures.BranchB, Guid.Parse("40000000-0000-4000-8000-00000000000b"))
                    ]
                    : []));

        public Task<ImportCustomersResponse> ImportCustomersAsync(ImportCustomersRequest request, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();
        public Task<ImportStoresResponse> ImportStoresAsync(ImportStoresRequest request, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();
        public Task<ImportStoreVendorBranchesResponse> ImportStoreVendorBranchesAsync(ImportStoreVendorBranchesRequest request, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();
        public Task<bool> IsVendorAssignedToStoreAsync(Guid storeId, Guid vendorId, CancellationToken cancellationToken = default) =>
            Task.FromResult(false);
        public Task<bool> IsStoreAccessibleAsync(Guid userId, Guid customerId, Guid storeId, CancellationToken cancellationToken = default) =>
            Task.FromResult(storeId == CommerceBaselineFixtures.Store1);
        public Task<CustomerStorefrontAudienceLookup> GetStorefrontAudienceAsync(Guid userId, Guid customerId, Guid storeId, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();
        public Task<IReadOnlyList<Guid>> GetAssignedCustomerCategoryIdsAsync(Guid customerId, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<Guid>>([]);
        public Task<IReadOnlyList<Guid>> GetAssignedStoreCategoryIdsAsync(Guid storeId, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<Guid>>([]);
        public Task<IReadOnlyDictionary<Guid, string>> GetCustomerNamesAsync(IReadOnlyList<Guid> customerIds, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyDictionary<Guid, string>>(new Dictionary<Guid, string>());
        public Task<IReadOnlyDictionary<Guid, string>> GetCustomerCategoryNamesAsync(IReadOnlyList<Guid> customerCategoryIds, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyDictionary<Guid, string>>(new Dictionary<Guid, string>());
        public Task<IReadOnlyDictionary<Guid, string>> GetStoreCategoryNamesAsync(IReadOnlyList<Guid> storeCategoryIds, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyDictionary<Guid, string>>(new Dictionary<Guid, string>());
    }

    private sealed class ScopeCatalog : ICatalogApi
    {
        public Task<Result<CatalogProductDiscountFacts>> GetProductDiscountFactsAsync(
            Guid productId, Guid customerId, Guid storeId, Guid userId, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();
        public Task<ImportCatalogProductsResponse> ImportProductsAsync(ImportCatalogProductsRequest request, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();
        public Task<ImportCatalogBrandsResponse> ImportBrandsAsync(ImportCatalogBrandsRequest request, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();
        public Task<ImportCatalogCategoriesResponse> ImportCategoriesAsync(ImportCatalogCategoriesRequest request, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();
        public Task<ImportCatalogProductCategoriesResponse> ImportProductCategoriesAsync(ImportCatalogProductCategoriesRequest request, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();
        public Task<IReadOnlyList<CatalogProductLookupItem>> LookupProductsAsync(
            IReadOnlyCollection<Guid> productIds, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<CatalogProductLookupItem>>(
            [
                .. productIds.Select(id => new CatalogProductLookupItem(
                    id, "Product", "SKU", 1, 0, 1, 1000m,
                    VendorId: CommerceBaselineFixtures.CompanyA,
                    IsActive: true))
            ]);
    }

    private sealed class ScopePricing : IPricingApi
    {
        public Task<Result<IReadOnlyList<PricingSupplyOffer>>> ResolveActiveSupplyPairsAsync(
            IReadOnlyList<PricingSupplyPair> pairs,
            CancellationToken cancellationToken = default)
        {
            PricingSupplyOffer[] offers =
            [
                .. pairs
                    .Where(pair => pair.VendorBranchId == CommerceBaselineFixtures.BranchA1
                        && pair.VendorId == CommerceBaselineFixtures.CompanyA
                        && pair.ProductId != CommerceBaselineFixtures.Product4NoOffer)
                    .Select(pair => new PricingSupplyOffer(
                        pair.ProductId,
                        pair.VendorId,
                        pair.VendorBranchId,
                        Guid.Parse("90000000-0000-4000-8000-000000000001"),
                        6,
                        "active"))
            ];
            return Task.FromResult(Result.Success<IReadOnlyList<PricingSupplyOffer>>(offers));
        }

        public Task<IReadOnlyList<PricingActiveBranchProduct>> GetActiveBranchProductsAsync(
            IReadOnlyCollection<Guid> vendorBranchIds,
            CancellationToken cancellationToken = default) =>
            throw new InvalidOperationException("cartesian");

        public Task<ImportPricingVendorProductsResponse> ImportVendorProductsAsync(ImportPricingVendorProductsRequest request, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<ImportPricingVendorPricesResponse> ImportVendorPricesAsync(ImportPricingVendorPricesRequest request, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<IReadOnlyList<PricingVendorListPrice>> GetVendorListPricesAsync(IReadOnlyList<PricingVendorListPriceItem> items, Guid? vendorId = null, Guid? customerId = null, Guid? storeId = null, Guid userId = default, bool isVisitorSession = false, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<IReadOnlyList<PricingVendorListPrice>> GetVendorListPricesAsync(IReadOnlyList<PricingVendorListPriceItem> items, Guid? vendorId, Guid? customerId, Guid? storeId, IReadOnlyCollection<Guid> allowedVendorBranchIds, Guid userId = default, bool isVisitorSession = false, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<IReadOnlyList<Guid>> GetActiveProductIdsForBranchesAsync(IReadOnlyCollection<Guid> vendorBranchIds, IReadOnlyCollection<Guid> productIds, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<IReadOnlyList<Guid>> GetActiveProductIdsForVendorAsync(Guid vendorId, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<IReadOnlyList<PricingActiveBranchProduct>> GetActiveVendorOffersAsync(Guid vendorId, IReadOnlyCollection<Guid> productIds, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<PricingBranchProductIdsLookup> GetActiveProductIdsForBranchAsync(Guid vendorBranchId, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<IReadOnlyList<PricingActiveBranchProduct>> GetActiveBranchProductsAsync(IReadOnlyCollection<Guid> vendorBranchIds, IReadOnlyCollection<Guid> productIds, CancellationToken cancellationToken = default) => throw new InvalidOperationException("cartesian");
        public Task<IReadOnlyList<VendorLookup>> GetVendorsAsync(CancellationToken cancellationToken = default) => Task.FromResult<IReadOnlyList<VendorLookup>>([]);
    }
}
