using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Catalog.Application.Products.Queries.Shared;
using OrderPro.Modules.Catalog.PublicApi;
using OrderPro.Modules.Customers.PublicApi;
using OrderPro.Modules.Pricing.PublicApi;

namespace OrderPro.Modules.Catalog.UnitTests.Products;

public sealed class StoreSupplyScopeTests
{
    private static readonly Guid StoreId = Guid.Parse("31000000-0000-4000-8000-000000000001");
    private static readonly Guid CompanyA = Guid.Parse("41000000-0000-4000-8000-00000000000a");
    private static readonly Guid CompanyB = Guid.Parse("41000000-0000-4000-8000-00000000000b");
    private static readonly Guid BranchA1 = Guid.Parse("51000000-0000-4000-8000-0000000000a1");
    private static readonly Guid BranchA2 = Guid.Parse("51000000-0000-4000-8000-0000000000a2");
    private static readonly Guid BranchB = Guid.Parse("51000000-0000-4000-8000-0000000000b1");
    private static readonly Guid ProductA = Guid.Parse("61000000-0000-4000-8000-000000000001");
    private static readonly Guid ProductB = Guid.Parse("61000000-0000-4000-8000-000000000002");
    private static readonly Guid ProductNoOwner = Guid.Parse("61000000-0000-4000-8000-000000000003");
    private static readonly Guid OfferA = Guid.Parse("91000000-0000-4000-8000-000000000001");
    private static readonly Guid OfferB = Guid.Parse("91000000-0000-4000-8000-000000000002");

    [Fact]
    public async Task Store_without_a_branch_returns_no_supply()
    {
        Result<StoreProductScope> scope = await Resolve([], [ProductA]);
        Assert.True(scope.IsSuccess);
        Assert.Empty(scope.Value.ProductIds);
    }

    [Fact]
    public async Task Wrong_company_branch_does_not_supply_the_product()
    {
        var pricing = new RecordingPricing();
        Result<StoreProductScope> scope = await Resolve(
            [new CustomerStoreVendorBranch(BranchB, CompanyB)],
            [ProductA],
            pricing);
        Assert.True(scope.IsSuccess);
        Assert.Empty(scope.Value.ProductIds);
        Assert.Empty(pricing.Pairs);
    }

    [Fact]
    public async Task Same_company_other_branch_is_not_searched()
    {
        var pricing = new RecordingPricing();
        Result<StoreProductScope> scope = await Resolve(
            [new CustomerStoreVendorBranch(BranchA1, CompanyA)],
            [ProductA],
            pricing);
        Assert.True(scope.IsSuccess);
        PricingSupplyPair pair = Assert.Single(pricing.Pairs);
        Assert.Equal(ProductA, pair.ProductId);
        Assert.Equal(BranchA1, pair.VendorBranchId);
        Assert.Equal(CompanyA, pair.VendorId);
        Assert.DoesNotContain(pricing.Pairs, item => item.VendorBranchId == BranchA2);
    }

    [Fact]
    public async Task Two_companies_search_only_their_own_pairs()
    {
        var pricing = new RecordingPricing();
        Result<StoreProductScope> scope = await Resolve(
            [
                new CustomerStoreVendorBranch(BranchA1, CompanyA),
                new CustomerStoreVendorBranch(BranchB, CompanyB)
            ],
            [ProductA, ProductB],
            pricing);
        Assert.True(scope.IsSuccess);
        Assert.Equal(2, pricing.Pairs.Count);
        Assert.Contains(pricing.Pairs, pair => pair.ProductId == ProductA && pair.VendorBranchId == BranchA1);
        Assert.Contains(pricing.Pairs, pair => pair.ProductId == ProductB && pair.VendorBranchId == BranchB);
        Assert.DoesNotContain(pricing.Pairs, pair => pair.ProductId == ProductA && pair.VendorBranchId == BranchB);
        Assert.DoesNotContain(pricing.Pairs, pair => pair.ProductId == ProductB && pair.VendorBranchId == BranchA1);
    }

    [Fact]
    public async Task Inactive_offer_is_not_visible()
    {
        var pricing = new RecordingPricing { Status = "missing" };
        Result<StoreProductScope> scope = await Resolve(
            [new CustomerStoreVendorBranch(BranchA1, CompanyA)],
            [ProductA],
            pricing);
        Assert.True(scope.IsSuccess);
        Assert.Empty(scope.Value.ProductIds);
        Assert.Equal("offer_unavailable", Assert.Single(scope.Value.Decisions!).Reason);
    }

    [Fact]
    public async Task Product_without_owner_is_not_visible()
    {
        Result<StoreProductScope> scope = await Resolve(
            [new CustomerStoreVendorBranch(BranchA1, CompanyA)],
            [ProductNoOwner]);
        Assert.True(scope.IsSuccess);
        Assert.Empty(scope.Value.ProductIds);
        Assert.Equal("product_owner_missing", Assert.Single(scope.Value.Decisions!).Reason);
        Assert.Null(Assert.Single(scope.Value.Decisions!).VendorProductId);
    }

    [Fact]
    public async Task Visitor_branch_outside_the_store_does_not_widen_scope()
    {
        Result<StoreProductScope> scope = await Resolve(
            [new CustomerStoreVendorBranch(BranchA1, CompanyA)],
            [ProductA],
            visitorBranchId: BranchA2);
        Assert.True(scope.IsSuccess);
        Assert.Empty(scope.Value.ProductIds);
    }

    [Fact]
    public async Task Ambiguous_store_mapping_is_a_controlled_failure()
    {
        Result<StoreProductScope> scope = await Resolve(
            [
                new CustomerStoreVendorBranch(BranchA1, CompanyA),
                new CustomerStoreVendorBranch(BranchA2, CompanyA)
            ],
            [ProductA]);
        Assert.True(scope.IsFailure);
        Assert.Equal("Products.SupplyScopeUnavailable", scope.Error.Code);
    }

    [Fact]
    public async Task Dependency_failure_is_not_an_empty_catalog()
    {
        Result<StoreProductScope> scope = await StoreBranchProductResolver.ResolveAsync(
            new FakeCustomers(fail: true, []),
            new RecordingPricing(),
            new FakeCatalog(),
            StoreId,
            vendorId: null,
            allowedVendorBranchId: null,
            [ProductA],
            visitorProductIds: null,
            CancellationToken.None);
        Assert.True(scope.IsFailure);
        Assert.Equal("Products.SupplyScopeUnavailable", scope.Error.Code);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(25)]
    [InlineData(101)]
    public async Task Query_count_follows_batches_not_branch_cartesian_product(int count)
    {
        Guid[] productIds = [.. Enumerable.Range(1, count).Select(index => Guid.Parse($"62000000-0000-4000-8000-{index:D12}"))];
        var catalog = new FakeCatalog(productIds);
        var pricing = new RecordingPricing();
        var customers = new FakeCustomers(fail: false, [new CustomerStoreVendorBranch(BranchA1, CompanyA)]);
        Result<StoreProductScope> scope = await StoreBranchProductResolver.ResolveAsync(
            customers,
            pricing,
            catalog,
            StoreId,
            vendorId: null,
            allowedVendorBranchId: null,
            productIds,
            visitorProductIds: null,
            CancellationToken.None);

        Assert.True(scope.IsSuccess);
        Assert.Equal(1, customers.Calls);
        Assert.Equal(1, catalog.Calls);
        Assert.Equal(count <= 500 ? 1 : 2, pricing.Calls);
        Assert.Equal(count, pricing.Pairs.Count);
        Assert.All(pricing.Pairs, pair => Assert.Equal(BranchA1, pair.VendorBranchId));
    }

    private static Task<Result<StoreProductScope>> Resolve(
        IReadOnlyList<CustomerStoreVendorBranch> branches,
        IReadOnlyList<Guid> productIds,
        RecordingPricing? pricing = null,
        Guid? visitorBranchId = null) =>
        StoreBranchProductResolver.ResolveAsync(
            new FakeCustomers(fail: false, branches),
            pricing ?? new RecordingPricing(),
            new FakeCatalog(),
            StoreId,
            vendorId: null,
            visitorBranchId,
            productIds,
            visitorProductIds: null,
            CancellationToken.None);

    private sealed class FakeCustomers(bool fail, IReadOnlyList<CustomerStoreVendorBranch> branches) : ICustomerDirectoryApi, ICustomerStoreAccessApi
    {
        public int Calls { get; private set; }

        public Task<Result<IReadOnlyList<CustomerStoreVendorBranch>>> GetStoreVendorBranchesAsync(
            Guid storeId,
            CancellationToken cancellationToken = default)
        {
            Calls++;
            return Task.FromResult(fail
                ? Result.Failure<IReadOnlyList<CustomerStoreVendorBranch>>(
                    Error.Problem("Customers.StoreVendorBranchesUnavailable", "unavailable"))
                : Result.Success(branches));
        }

        public Task<IReadOnlyList<Guid>> GetStoreVendorBranchIdsAsync(Guid storeId, CancellationToken cancellationToken = default) =>
            throw new InvalidOperationException("branch ids without vendor must not be used");
        public Task<bool> IsVendorAssignedToStoreAsync(Guid storeId, Guid vendorId, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<bool> IsStoreAccessibleAsync(Guid userId, Guid customerId, Guid storeId, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<CustomerStorefrontAudienceLookup> GetStorefrontAudienceAsync(Guid userId, Guid customerId, Guid storeId, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<IReadOnlyList<Guid>> GetAssignedCustomerCategoryIdsAsync(Guid customerId, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<IReadOnlyList<Guid>> GetAssignedStoreCategoryIdsAsync(Guid storeId, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<IReadOnlyDictionary<Guid, string>> GetCustomerNamesAsync(IReadOnlyList<Guid> customerIds, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<IReadOnlyDictionary<Guid, string>> GetCustomerCategoryNamesAsync(IReadOnlyList<Guid> customerCategoryIds, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<IReadOnlyDictionary<Guid, string>> GetStoreCategoryNamesAsync(IReadOnlyList<Guid> storeCategoryIds, CancellationToken cancellationToken = default) => throw new NotSupportedException();
    
        Task<Result> ICustomerDirectoryApi.EnsureRegisteredCustomerAsync(Guid userId, string firstName, string lastName, string mobile, string nationalCode, CancellationToken cancellationToken) => throw new NotSupportedException();
        Task<IReadOnlyList<Guid>> ICustomerDirectoryApi.FindNearbyActiveStoreIdsAsync(Guid originStoreId, double radiusKilometers, int maxCandidates, CancellationToken cancellationToken) => throw new NotSupportedException();
        Task<IReadOnlyList<Guid>> ICustomerDirectoryApi.GetAssignedVendorIdsForStoreAsync(Guid storeId, CancellationToken cancellationToken) => throw new NotSupportedException();
        Task<IReadOnlyDictionary<Guid, string>> ICustomerDirectoryApi.GetStoreNamesAsync(IReadOnlyList<Guid> storeIds, CancellationToken cancellationToken) => throw new NotSupportedException();
        Task<Result<IReadOnlyDictionary<Guid, string>>> ICustomerDirectoryApi.LookupCustomerNamesAsync(IReadOnlyList<Guid> customerIds, CancellationToken cancellationToken) => throw new NotSupportedException();
        Task<Result<IReadOnlyDictionary<Guid, string>>> ICustomerDirectoryApi.LookupStoreNamesAsync(IReadOnlyList<Guid> storeIds, CancellationToken cancellationToken) => throw new NotSupportedException();
        Task<Result<IReadOnlyList<Guid>>> ICustomerDirectoryApi.LookupStoreVendorBranchIdsAsync(Guid storeId, CancellationToken cancellationToken) => throw new NotSupportedException();
        Task<bool> ICustomerStoreAccessApi.CanAccessFinancialScopeAsync(Guid userId, Guid customerId, CancellationToken cancellationToken) => throw new NotSupportedException();
        Task<bool> ICustomerStoreAccessApi.CanAccessStoreOrderHistoryAsync(Guid userId, Guid customerId, Guid storeId, CancellationToken cancellationToken) => throw new NotSupportedException();
        Task<Result<bool>> ICustomerStoreAccessApi.CheckStoreAccessAsync(Guid userId, Guid customerId, Guid storeId, CancellationToken cancellationToken) => throw new NotSupportedException();
        Task<Result> ICustomerStoreAccessApi.EnsurePricingScopeAsync(Guid? customerId, Guid? storeId, Guid userId, CancellationToken cancellationToken) => throw new NotSupportedException();
        Task<CustomerDiscountAudienceLookup> ICustomerStoreAccessApi.GetDiscountAudienceAsync(Guid userId, Guid customerId, Guid? storeId, bool delegated, CancellationToken cancellationToken) => throw new NotSupportedException();
        Task<Result<CustomerDiscountCategories>> ICustomerStoreAccessApi.GetDiscountCategoriesAsync(Guid userId, Guid customerId, Guid? storeId, CancellationToken cancellationToken) => throw new NotSupportedException();
        Task<VendorBranchAccessRequestStatus?> ICustomerStoreAccessApi.GetLatestVendorBranchAccessRequestStatusAsync(Guid storeId, Guid customerId, Guid vendorId, CancellationToken cancellationToken) => throw new NotSupportedException();
        Task<Result<IReadOnlyList<CustomerOrderableBranch>>> ICustomerStoreAccessApi.GetOrderableBranchesAsync(Guid userId, Guid customerId, Guid storeId, bool delegated, CancellationToken cancellationToken) => throw new NotSupportedException();
        Task<Result<IReadOnlyList<Guid>>> ICustomerStoreAccessApi.GetOrderableVendorBranchIdsAsync(Guid userId, Guid customerId, Guid storeId, bool delegated, CancellationToken cancellationToken) => throw new NotSupportedException();
        Task<Result<CustomerStorefrontAudience>> ICustomerStoreAccessApi.GetStorefrontAudienceForUserAsync(Guid userId, Guid customerId, Guid storeId, CancellationToken cancellationToken) => throw new NotSupportedException();
        Task<Result<VendorBranchAccessRequestStatus?>> ICustomerStoreAccessApi.LookupVendorBranchAccessRequestStatusAsync(Guid storeId, Guid customerId, Guid vendorId, CancellationToken cancellationToken) => throw new NotSupportedException();
        Task<Result<bool>> ICustomerStoreAccessApi.ValidateActiveResourceScopeAsync(Guid customerId, Guid? storeId, CancellationToken cancellationToken) => throw new NotSupportedException();
    }

    private sealed class FakeCatalog(IReadOnlyCollection<Guid>? ownedIds = null) : ICatalogQueryApi
    {
        public int Calls { get; private set; }

        public Task<Result<IReadOnlyList<CatalogProductLookupItem>>> LookupProductsResultAsync(
            IReadOnlyCollection<Guid> productIds,
            CancellationToken cancellationToken = default)
        {
            Calls++;
            HashSet<Guid>? owned = ownedIds is null ? null : [.. ownedIds];
            CatalogProductLookupItem[] items =
            [
                .. productIds.Select(id => new CatalogProductLookupItem(
                    id,
                    "Product",
                    "SKU",
                    1,
                    0,
                    1,
                    1000m,
                    VendorId: OwnerOf(id),
                    IsActive: true))
                .Where(item => owned is null || owned.Contains(item.Id) || item.Id == ProductA || item.Id == ProductB || item.Id == ProductNoOwner)
            ];
            return Task.FromResult(Result.Success<IReadOnlyList<CatalogProductLookupItem>>(items));
        }

        public Task<Result<CatalogProductDiscountFacts>> GetProductDiscountFactsAsync(Guid productId, Guid customerId, Guid storeId, Guid userId, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<IReadOnlyList<CatalogProductLookupItem>> LookupProductsAsync(IReadOnlyCollection<Guid> productIds, CancellationToken cancellationToken = default) => throw new NotSupportedException();

        private static Guid? OwnerOf(Guid productId)
        {
            if (productId == ProductNoOwner)
            {
                return null;
            }

            return productId == ProductB ? CompanyB : CompanyA;
        }
    }

    private sealed class RecordingPricing : IPricingQueryApi
    {
        public string Status { get; init; } = "active";
        public int Calls { get; private set; }
        public List<PricingSupplyPair> Pairs { get; } = [];

        public Task<Result<IReadOnlyList<PricingSupplyOffer>>> ResolveActiveSupplyPairsAsync(
            IReadOnlyList<PricingSupplyPair> pairs,
            CancellationToken cancellationToken = default)
        {
            Calls++;
            Pairs.AddRange(pairs);
            PricingSupplyOffer[] offers =
            [
                .. pairs.Select(pair => new PricingSupplyOffer(
                    pair.ProductId,
                    pair.VendorId,
                    pair.VendorBranchId,
                    OfferOf(pair.ProductId),
                    1,
                    Status))
            ];
            return Task.FromResult(Result.Success<IReadOnlyList<PricingSupplyOffer>>(offers));
        }

        public Task<IReadOnlyList<PricingVendorListPrice>> GetVendorListPricesAsync(IReadOnlyList<PricingVendorListPriceItem> items, Guid? vendorId = null, Guid? customerId = null, Guid? storeId = null, Guid userId = default, bool isVisitorSession = false, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<IReadOnlyList<PricingVendorListPrice>> GetVendorListPricesAsync(IReadOnlyList<PricingVendorListPriceItem> items, Guid? vendorId, Guid? customerId, Guid? storeId, IReadOnlyCollection<Guid> allowedVendorBranchIds, Guid userId = default, bool isVisitorSession = false, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<IReadOnlyList<Guid>> GetActiveProductIdsForBranchesAsync(IReadOnlyCollection<Guid> vendorBranchIds, IReadOnlyCollection<Guid> productIds, CancellationToken cancellationToken = default) => throw new InvalidOperationException("cartesian");
        public Task<IReadOnlyList<Guid>> GetActiveProductIdsForVendorAsync(Guid vendorId, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<IReadOnlyList<PricingActiveBranchProduct>> GetActiveVendorOffersAsync(Guid vendorId, IReadOnlyCollection<Guid> productIds, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<PricingBranchProductIdsLookup> GetActiveProductIdsForBranchAsync(Guid vendorBranchId, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<IReadOnlyList<PricingActiveBranchProduct>> GetActiveBranchProductsAsync(IReadOnlyCollection<Guid> vendorBranchIds, CancellationToken cancellationToken = default) => throw new InvalidOperationException("cartesian");
        public Task<IReadOnlyList<PricingActiveBranchProduct>> GetActiveBranchProductsAsync(IReadOnlyCollection<Guid> vendorBranchIds, IReadOnlyCollection<Guid> productIds, CancellationToken cancellationToken = default) => throw new InvalidOperationException("cartesian");
        public Task<IReadOnlyList<VendorLookup>> GetVendorsAsync(CancellationToken cancellationToken = default) => Task.FromResult<IReadOnlyList<VendorLookup>>([]);

        private Guid OfferOf(Guid productId)
        {
            if (Status != "active")
            {
                return Guid.Empty;
            }

            return productId == ProductB ? OfferB : OfferA;
        }
    }
}
