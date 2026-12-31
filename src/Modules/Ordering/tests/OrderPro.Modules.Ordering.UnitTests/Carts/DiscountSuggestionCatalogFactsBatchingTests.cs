using OrderPro.Modules.Ordering.Application.Carts.Queries.Persistence;
using OrderPro.Modules.Ordering.Application.Carts;
using OrderPro.Modules.Ordering.Application.Carts.Queries.GetCart;
using OrderPro.Modules.Ordering.Application.Carts.Queries.GetCartCount;
using OrderPro.Modules.Ordering.Application.Carts.Queries.GetCartQuantitySnapshot;
using OrderPro.Modules.Ordering.Application.Carts.Queries.GetCarts;
using OrderPro.Modules.Ordering.PublicApi;
using Microsoft.Extensions.Logging.Abstractions;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Catalog.PublicApi;
using OrderPro.Modules.Customers.PublicApi;
using OrderPro.Modules.Engagement.PublicApi;
using OrderPro.Modules.Inventory.PublicApi;
using OrderPro.Modules.Ordering.Application.Abstractions.Catalog;
using OrderPro.Modules.Ordering.Application.Carts.Queries.GetCartDiscountSuggestions;
using OrderPro.Modules.Pricing.PublicApi;

namespace OrderPro.Modules.Ordering.UnitTests.Carts;

/// <summary>
/// Regression for Stage catalog-facts failure: cart lines plus suggestion
/// candidates were sent to Catalog in one call and exceeded the 100-id cap.
/// </summary>
public sealed class DiscountSuggestionCatalogFactsBatchingTests
{
    private static readonly Guid CustomerId = Guid.Parse("f83a43a4-fba2-4705-99d2-315a735ac513");
    private static readonly Guid StoreId = Guid.Parse("ae32722e-e9cf-42c2-aacc-995bfe083464");
    private static readonly Guid ActorUserId = Guid.Parse("10000000-0000-0000-0000-000000000001");
    private static readonly Error InvalidProductIds =
        Error.Problem("Products.InvalidProductIds", "لیست شناسه محصولات نامعتبر است.");

    [Fact]
    public async Task Cart_of_15_plus_100_candidates_must_not_fail_catalog_facts_with_invalid_product_ids()
    {
        Guid[] cartProductIds = Ids(15, offset: 1);
        Guid[] candidateProductIds = Ids(100, offset: 16);
        Guid[] factProductIds = [.. cartProductIds.Concat(candidateProductIds).Distinct()];
        Assert.Equal(115, factProductIds.Length);

        var catalog = new LimitEnforcingCatalog();
        GetCartDiscountSuggestionsQueryHandler handler = CreateHandler(catalog);

        Result<IReadOnlyDictionary<Guid, CatalogDiscountFacts>> result =
            await handler.LoadCatalogFactsAsync(
                factProductIds,
                CustomerId,
                StoreId,
                ActorUserId,
                TestContext.Current.CancellationToken);

        string? failureDetail = null;
        if (result.IsFailure)
        {
            int firstBatchSize = catalog.Calls.Count == 0 ? 0 : catalog.Calls[0].Length;
            failureDetail =
                $"Catalog facts failed with {result.Error.Code} after {catalog.Calls.Count} call(s); first batch size {firstBatchSize}.";
        }

        Assert.True(result.IsSuccess, failureDetail);
        Assert.Equal(115, result.Value.Count);
        Assert.All(catalog.Calls, batch => Assert.True(batch.Length <= 100));
        Assert.Equal(2, catalog.Calls.Count);
        Assert.Equal(100, catalog.Calls[0].Length);
        Assert.Equal(15, catalog.Calls[1].Length);
        Assert.DoesNotContain(catalog.Calls.SelectMany(batch => batch), id => id == Guid.Empty);
    }

    [Theory]
    [InlineData(0, 0)]
    [InlineData(1, 1)]
    [InlineData(99, 1)]
    [InlineData(100, 1)]
    [InlineData(101, 2)]
    [InlineData(115, 2)]
    [InlineData(199, 2)]
    [InlineData(200, 2)]
    [InlineData(201, 3)]
    [InlineData(205, 3)]
    [InlineData(500, 5)]
    [InlineData(1000, 10)]
    public async Task Distinct_id_count_maps_to_expected_catalog_call_count(int distinctCount, int expectedCalls)
    {
        var catalog = new LimitEnforcingCatalog();
        GetCartDiscountSuggestionsQueryHandler handler = CreateHandler(catalog);
        Guid[] ids = Ids(distinctCount, offset: 1);

        Result<IReadOnlyDictionary<Guid, CatalogDiscountFacts>> result =
            await handler.LoadCatalogFactsAsync(
                ids,
                CustomerId,
                StoreId,
                ActorUserId,
                TestContext.Current.CancellationToken);

        Assert.True(result.IsSuccess, result.IsFailure ? result.Error.Code : null);
        Assert.Equal(distinctCount, result.Value.Count);
        Assert.Equal(expectedCalls, catalog.Calls.Count);
        Assert.All(catalog.Calls, batch => Assert.InRange(batch.Length, 1, 100));
        if (distinctCount == 0)
        {
            Assert.Empty(catalog.Calls);
        }
    }

    [Fact]
    public async Task Duplicate_and_empty_ids_are_normalized_before_catalog_is_called()
    {
        var first = Guid.Parse("20000000-0000-0000-0000-000000000001");
        var second = Guid.Parse("20000000-0000-0000-0000-000000000002");
        var catalog = new LimitEnforcingCatalog();
        GetCartDiscountSuggestionsQueryHandler handler = CreateHandler(catalog);

        Result<IReadOnlyDictionary<Guid, CatalogDiscountFacts>> result =
            await handler.LoadCatalogFactsAsync(
                [first, Guid.Empty, first, second, Guid.Empty, second],
                CustomerId,
                StoreId,
                ActorUserId,
                TestContext.Current.CancellationToken);

        Assert.True(result.IsSuccess, result.IsFailure ? result.Error.Code : null);
        Assert.Equal(2, result.Value.Count);
        Assert.True(result.Value.ContainsKey(first));
        Assert.True(result.Value.ContainsKey(second));
        Guid[] sent = Assert.Single(catalog.Calls);
        Assert.Equal([first, second], sent);
    }

    [Fact]
    public async Task Second_batch_failure_fails_the_whole_facts_load()
    {
        var catalog = new LimitEnforcingCatalog { FailOnCall = 2 };
        GetCartDiscountSuggestionsQueryHandler handler = CreateHandler(catalog);

        Result<IReadOnlyDictionary<Guid, CatalogDiscountFacts>> result =
            await handler.LoadCatalogFactsAsync(
                Ids(115, offset: 1),
                CustomerId,
                StoreId,
                ActorUserId,
                TestContext.Current.CancellationToken);

        Assert.True(result.IsFailure);
        Assert.Equal("Catalog.Unavailable", result.Error.Code);
        Assert.Equal(2, catalog.Calls.Count);
    }

    [Fact]
    public async Task Incomplete_batch_response_is_not_treated_as_complete()
    {
        var catalog = new LimitEnforcingCatalog { DropLastIdOnCall = 2 };
        GetCartDiscountSuggestionsQueryHandler handler = CreateHandler(catalog);

        Result<IReadOnlyDictionary<Guid, CatalogDiscountFacts>> result =
            await handler.LoadCatalogFactsAsync(
                Ids(115, offset: 1),
                CustomerId,
                StoreId,
                ActorUserId,
                TestContext.Current.CancellationToken);

        Assert.True(result.IsFailure);
        Assert.Equal("Ordering.CatalogFactsFailed", result.Error.Code);
    }

    [Fact]
    public async Task Contradictory_duplicate_facts_are_rejected()
    {
        var productId = Guid.Parse("20000000-0000-0000-0000-000000000001");
        var catalog = new LimitEnforcingCatalog { ReturnContradictoryDuplicateFor = productId };
        GetCartDiscountSuggestionsQueryHandler handler = CreateHandler(catalog);

        Result<IReadOnlyDictionary<Guid, CatalogDiscountFacts>> result =
            await handler.LoadCatalogFactsAsync(
                [productId],
                CustomerId,
                StoreId,
                ActorUserId,
                TestContext.Current.CancellationToken);

        Assert.True(result.IsFailure);
        Assert.Equal("Ordering.CatalogFactsFailed", result.Error.Code);
    }

    [Fact]
    public async Task Unexpected_product_id_in_catalog_response_is_rejected()
    {
        var requested = Guid.Parse("20000000-0000-0000-0000-000000000001");
        var catalog = new LimitEnforcingCatalog
        {
            ExtraUnrequestedId = Guid.Parse("20000000-0000-0000-0000-000000000099")
        };
        GetCartDiscountSuggestionsQueryHandler handler = CreateHandler(catalog);

        Result<IReadOnlyDictionary<Guid, CatalogDiscountFacts>> result =
            await handler.LoadCatalogFactsAsync(
                [requested],
                CustomerId,
                StoreId,
                ActorUserId,
                TestContext.Current.CancellationToken);

        Assert.True(result.IsFailure);
        Assert.Equal("Ordering.CatalogFactsFailed", result.Error.Code);
    }

    [Fact]
    public async Task Cancellation_stops_before_later_batches()
    {
        using var cts = new CancellationTokenSource();
        var catalog = new LimitEnforcingCatalog { CancelAfterCall = 1, Cancellation = cts };
        GetCartDiscountSuggestionsQueryHandler handler = CreateHandler(catalog);

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            handler.LoadCatalogFactsAsync(
                Ids(115, offset: 1),
                CustomerId,
                StoreId,
                ActorUserId,
                cts.Token));

        Assert.Single(catalog.Calls);
    }

    [Fact]
    public async Task Timeout_from_catalog_is_propagated_as_failure_or_cancellation()
    {
        var catalog = new LimitEnforcingCatalog { TimeoutOnCall = 1 };
        GetCartDiscountSuggestionsQueryHandler handler = CreateHandler(catalog);

        await Assert.ThrowsAsync<TimeoutException>(() =>
            handler.LoadCatalogFactsAsync(
                Ids(10, offset: 1),
                CustomerId,
                StoreId,
                ActorUserId,
                TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Empty_store_id_fails_without_calling_catalog()
    {
        var catalog = new LimitEnforcingCatalog();
        GetCartDiscountSuggestionsQueryHandler handler = CreateHandler(catalog);

        Result<IReadOnlyDictionary<Guid, CatalogDiscountFacts>> result =
            await handler.LoadCatalogFactsAsync(
                Ids(3, offset: 1),
                CustomerId,
                Guid.Empty,
                ActorUserId,
                TestContext.Current.CancellationToken);

        Assert.True(result.IsFailure);
        Assert.Equal("Ordering.CatalogStoreRequired", result.Error.Code);
        Assert.Empty(catalog.Calls);
    }

    private static GetCartDiscountSuggestionsQueryHandler CreateHandler(ICatalogQueryApi catalog) =>
        new(
            new UnusedCartQueryRepository(),
            catalog,
            new UnusedCustomerApi(),
            new UnusedCustomerApi(),
            new UnusedPricingApi(),
            new UnusedEngagementApi(),
            new UnusedInventoryApi(),
            NullLogger<GetCartDiscountSuggestionsQueryHandler>.Instance);

    private static Guid[] Ids(int count, int offset) =>
    [
        .. Enumerable.Range(0, count)
            .Select(index => Guid.Parse($"20000000-0000-0000-0000-{(offset + index):D12}"))
    ];

    private sealed class LimitEnforcingCatalog : ICatalogQueryApi, ICatalogImportApi
    {
        public List<Guid[]> Calls { get; } = [];
        public int? FailOnCall { get; init; }
        public int? DropLastIdOnCall { get; init; }
        public int? CancelAfterCall { get; init; }
        public int? TimeoutOnCall { get; init; }
        public Guid? ReturnContradictoryDuplicateFor { get; init; }
        public Guid? ExtraUnrequestedId { get; init; }
        public CancellationTokenSource? Cancellation { get; init; }

        public Task<Result<CatalogProductDiscountFacts>> GetProductDiscountFactsAsync(
            Guid productId,
            Guid customerId,
            Guid storeId,
            Guid userId,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(Result.Success(Facts(productId)));

        public async Task<Result<IReadOnlyList<CatalogProductDiscountFacts>>> GetProductDiscountFactsManyAsync(
            IReadOnlyList<Guid> productIds,
            Guid customerId,
            Guid storeId,
            Guid userId,
            CancellationToken cancellationToken = default)
        {
            Calls.Add([.. productIds]);
            if (TimeoutOnCall == Calls.Count)
            {
                throw new TimeoutException("Catalog facts timed out.");
            }

            Guid[] ids = [.. productIds.Where(id => id != Guid.Empty).Distinct()];
            if (ids.Length is 0 or > 100)
            {
                return Result.Failure<IReadOnlyList<CatalogProductDiscountFacts>>(InvalidProductIds);
            }

            if (FailOnCall == Calls.Count)
            {
                return Result.Failure<IReadOnlyList<CatalogProductDiscountFacts>>(
                    Error.Problem("Catalog.Unavailable", "Catalog unavailable."));
            }

            List<CatalogProductDiscountFacts> facts = [.. ids.Select(Facts)];
            if (DropLastIdOnCall == Calls.Count && facts.Count > 0)
            {
                facts.RemoveAt(facts.Count - 1);
            }

            if (ReturnContradictoryDuplicateFor is Guid duplicateId && ids.Contains(duplicateId))
            {
                facts.Add(Facts(duplicateId) with { ProductName = "Other name" });
            }

            if (ExtraUnrequestedId is Guid extra)
            {
                facts.Add(Facts(extra));
            }

            if (CancelAfterCall == Calls.Count && Cancellation is not null)
            {
                await Cancellation.CancelAsync();
            }

            return Result.Success<IReadOnlyList<CatalogProductDiscountFacts>>(facts);
        }

        public Task<ImportCatalogProductsResponse> ImportProductsAsync(
            ImportCatalogProductsRequest request,
            CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<ImportCatalogBrandsResponse> ImportBrandsAsync(
            ImportCatalogBrandsRequest request,
            CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<ImportCatalogCategoriesResponse> ImportCategoriesAsync(
            ImportCatalogCategoriesRequest request,
            CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<ImportCatalogProductCategoriesResponse> ImportProductCategoriesAsync(
            ImportCatalogProductCategoriesRequest request,
            CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<IReadOnlyList<OrderPro.Modules.Catalog.PublicApi.CatalogProductLookupItem>> LookupProductsAsync(
            IReadOnlyCollection<Guid> productIds,
            CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        private static CatalogProductDiscountFacts Facts(Guid id) =>
            new(id, $"Product {id:N}", $"SKU-{id:N}", "piece", 1, 1000, 1, 1, 0m, [], null, null);
    }

    private sealed class UnusedCartQueryRepository : ICartQueryRepository
    {
        public Task<bool> IsOwnedAsync(Guid cartId, Guid actorUserId, CancellationToken cancellationToken) => throw new NotSupportedException();
        public Task<CartCountResponse> CountAsync(Guid cartId, CancellationToken cancellationToken) => throw new NotSupportedException();
        public Task<(CartScope? Scope, CurrentCartItem[] Items)> LoadDiscountScopeAsync(Guid cartId, Guid actorUserId, CancellationToken cancellationToken) => throw new NotSupportedException();
        public Task<(CartReadRow? cart, IReadOnlyList<CartItemReadRow> items)> GetCartAsync(Guid cartId, Guid actorUserId, CancellationToken cancellationToken) => throw new NotSupportedException();
        public Task<(IReadOnlyList<CartReadRow> carts, IReadOnlyList<CartItemReadRow> items)> GetCartsAsync(Guid actorUserId, Guid? storeId, CancellationToken cancellationToken) => throw new NotSupportedException();
        public Task<(Guid? CartId, PromotionCartQuantityLine[] Lines)> LoadQuantitySnapshotAsync(GetCartQuantitySnapshotQuery request, CancellationToken cancellationToken) => throw new NotSupportedException();
        public Task<byte[]?> GetOwnedVersionAsync(Guid cartId, Guid actorUserId, CancellationToken cancellationToken) => throw new NotSupportedException();
    }

    private sealed class UnusedCustomerApi : ICustomerStoreAccessApi, ICustomerDirectoryApi
    {

        public Task<IReadOnlyList<Guid>> GetStoreVendorBranchIdsAsync(
            Guid storeId, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<bool> IsVendorAssignedToStoreAsync(
            Guid storeId, Guid vendorId, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<bool> IsStoreAccessibleAsync(
            Guid userId, Guid customerId, Guid storeId, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<CustomerStorefrontAudienceLookup> GetStorefrontAudienceAsync(
            Guid userId, Guid customerId, Guid storeId, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<IReadOnlyList<Guid>> GetAssignedCustomerCategoryIdsAsync(
            Guid customerId, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<IReadOnlyList<Guid>> GetAssignedStoreCategoryIdsAsync(
            Guid storeId, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<IReadOnlyDictionary<Guid, string>> GetCustomerNamesAsync(
            IReadOnlyList<Guid> customerIds, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<IReadOnlyDictionary<Guid, string>> GetCustomerCategoryNamesAsync(
            IReadOnlyList<Guid> customerCategoryIds, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<IReadOnlyDictionary<Guid, string>> GetStoreCategoryNamesAsync(
            IReadOnlyList<Guid> storeCategoryIds, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        Task<bool> ICustomerStoreAccessApi.CanAccessStoreOrderHistoryAsync(
        Guid userId, Guid customerId, Guid storeId, CancellationToken cancellationToken) => throw new NotSupportedException();

        Task<Result<IReadOnlyList<Guid>>> ICustomerStoreAccessApi.GetOrderableVendorBranchIdsAsync(
        Guid userId,
        Guid customerId,
        Guid storeId,
        bool delegated,
        CancellationToken cancellationToken) => throw new NotSupportedException();

        Task<Result<IReadOnlyList<CustomerOrderableBranch>>> ICustomerStoreAccessApi.GetOrderableBranchesAsync(
        Guid userId,
        Guid customerId,
        Guid storeId,
        bool delegated,
        CancellationToken cancellationToken) => throw new NotSupportedException();

        Task<Result> ICustomerStoreAccessApi.EnsurePricingScopeAsync(
        Guid? customerId,
        Guid? storeId,
        Guid userId,
        CancellationToken cancellationToken) => throw new NotSupportedException();

        Task<VendorBranchAccessRequestStatus?> ICustomerStoreAccessApi.GetLatestVendorBranchAccessRequestStatusAsync(
        Guid storeId,
        Guid customerId,
        Guid vendorId,
        CancellationToken cancellationToken) => throw new NotSupportedException();

        Task<bool> ICustomerStoreAccessApi.CanAccessFinancialScopeAsync(
        Guid userId,
        Guid customerId,
        CancellationToken cancellationToken) => throw new NotSupportedException();

        Task<CustomerDiscountAudienceLookup> ICustomerStoreAccessApi.GetDiscountAudienceAsync(
        Guid userId,
        Guid customerId,
        Guid? storeId,
        bool delegated,
        CancellationToken cancellationToken) => throw new NotSupportedException();

        Task<Result<bool>> ICustomerStoreAccessApi.CheckStoreAccessAsync(
        Guid userId, Guid customerId, Guid storeId, CancellationToken cancellationToken) => throw new NotSupportedException();

        Task<Result<bool>> ICustomerStoreAccessApi.ValidateActiveResourceScopeAsync(
        Guid customerId, Guid? storeId, CancellationToken cancellationToken) => throw new NotSupportedException();

        Task<Result<CustomerStorefrontAudience>> ICustomerStoreAccessApi.GetStorefrontAudienceForUserAsync(
        Guid userId, Guid customerId, Guid storeId, CancellationToken cancellationToken) => throw new NotSupportedException();

        Task<Result<CustomerDiscountCategories>> ICustomerStoreAccessApi.GetDiscountCategoriesAsync(
        Guid userId, Guid customerId, Guid? storeId, CancellationToken cancellationToken) => throw new NotSupportedException();

        Task<Result<VendorBranchAccessRequestStatus?>> ICustomerStoreAccessApi.LookupVendorBranchAccessRequestStatusAsync(
        Guid storeId, Guid customerId, Guid vendorId, CancellationToken cancellationToken) => throw new NotSupportedException();

        Task<Result> ICustomerDirectoryApi.EnsureRegisteredCustomerAsync(
        Guid userId,
        string firstName,
        string lastName,
        string mobile,
        string nationalCode,
        CancellationToken cancellationToken) => throw new NotSupportedException();

        Task<IReadOnlyList<Guid>> ICustomerDirectoryApi.GetAssignedVendorIdsForStoreAsync(
        Guid storeId,
        CancellationToken cancellationToken) => throw new NotSupportedException();

        Task<IReadOnlyDictionary<Guid, string>> ICustomerDirectoryApi.GetStoreNamesAsync(
        IReadOnlyList<Guid> storeIds,
        CancellationToken cancellationToken) => throw new NotSupportedException();

        Task<IReadOnlyList<Guid>> ICustomerDirectoryApi.FindNearbyActiveStoreIdsAsync(
        Guid originStoreId,
        double radiusKilometers,
        int maxCandidates,
        CancellationToken cancellationToken) => throw new NotSupportedException();

        Task<Result<IReadOnlyDictionary<Guid, string>>> ICustomerDirectoryApi.LookupCustomerNamesAsync(
        IReadOnlyList<Guid> customerIds, CancellationToken cancellationToken) => throw new NotSupportedException();

        Task<Result<IReadOnlyDictionary<Guid, string>>> ICustomerDirectoryApi.LookupStoreNamesAsync(
        IReadOnlyList<Guid> storeIds, CancellationToken cancellationToken) => throw new NotSupportedException();

        Task<Result<IReadOnlyList<Guid>>> ICustomerDirectoryApi.LookupStoreVendorBranchIdsAsync(
        Guid storeId, CancellationToken cancellationToken) => throw new NotSupportedException();
    }

    private sealed class UnusedPricingApi : IPricingQueryApi, IPricingImportApi
    {
        public Task<ImportPricingVendorProductsResponse> ImportVendorProductsAsync(
            ImportPricingVendorProductsRequest request, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<ImportPricingVendorPricesResponse> ImportVendorPricesAsync(
            ImportPricingVendorPricesRequest request, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<IReadOnlyList<PricingVendorListPrice>> GetVendorListPricesAsync(
            IReadOnlyList<PricingVendorListPriceItem> items, Guid? vendorId = null, Guid? customerId = null,
            Guid? storeId = null, Guid userId = default, bool isVisitorSession = false,
            CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<IReadOnlyList<PricingVendorListPrice>> GetVendorListPricesAsync(
            IReadOnlyList<PricingVendorListPriceItem> items, Guid? vendorId, Guid? customerId, Guid? storeId,
            IReadOnlyCollection<Guid> allowedVendorBranchIds, Guid userId = default, bool isVisitorSession = false,
            CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<IReadOnlyList<Guid>> GetActiveProductIdsForBranchesAsync(
            IReadOnlyCollection<Guid> vendorBranchIds, IReadOnlyCollection<Guid> productIds,
            CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<IReadOnlyList<Guid>> GetActiveProductIdsForVendorAsync(
            Guid vendorId, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<IReadOnlyList<PricingActiveBranchProduct>> GetActiveVendorOffersAsync(
            Guid vendorId, IReadOnlyCollection<Guid> productIds, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<PricingBranchProductIdsLookup> GetActiveProductIdsForBranchAsync(
            Guid vendorBranchId, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<IReadOnlyList<PricingActiveBranchProduct>> GetActiveBranchProductsAsync(
            IReadOnlyCollection<Guid> vendorBranchIds, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<IReadOnlyList<PricingActiveBranchProduct>> GetActiveBranchProductsAsync(
            IReadOnlyCollection<Guid> vendorBranchIds, IReadOnlyCollection<Guid> productIds,
            CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<IReadOnlyList<VendorLookup>> GetVendorsAsync(CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();
    }

    private sealed class UnusedEngagementApi : IEngagementPricingApi, IEngagementReservationApi
    {
        public Task<IReadOnlyList<EngagementStaleReservation>> ListStaleReservationsAsync(
            DateTime olderThanUtc, int limit, DateTime? afterExpiresAtUtc = null, Guid? afterReservationId = null,
            CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<EngagementReservationCommitResult> ReleaseReservationAsync(
            Guid reservationId, Guid orderId, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<EngagementReservationCommitResult> CommitReservationAsync(
            Guid reservationId, Guid orderId, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<bool> IsReservationCommittedAsync(
            Guid reservationId, Guid orderId, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<EngagementReservationRecoveryStatus> GetReservationRecoveryStatusAsync(
            Guid reservationId, Guid orderId, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<IReadOnlyList<EngagementPricePreviewResult>> PreviewProductPricesAsync(
            IReadOnlyList<EngagementPricePreviewItem> items, Guid? customerId,
            IReadOnlyList<Guid> customerCategoryIds, IReadOnlyList<Guid> storeCategoryIds,
            Guid? vendorId = null, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<EngagementCartPricingResult> PriceCartAsync(
            Guid? customerId, IReadOnlyList<Guid> customerCategoryIds, IReadOnlyList<Guid> storeCategoryIds,
            IReadOnlyList<string> couponCodes, IReadOnlyList<EngagementCartPriceLine> previewLines,
            IReadOnlyList<EngagementCartPriceLine> quoteLines, Guid? paymentMethodId = null,
            CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<EngagementCartPricingResult> PreviewCartPricesAsync(
            Guid? customerId, IReadOnlyList<Guid> customerCategoryIds, IReadOnlyList<Guid> storeCategoryIds,
            IReadOnlyList<EngagementCartPriceLine> lines, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<EngagementCartPricingResult> QuoteCartAsync(
            Guid customerId, IReadOnlyList<Guid> customerCategoryIds, IReadOnlyList<Guid> storeCategoryIds,
            IReadOnlyList<string> couponCodes, IReadOnlyList<EngagementCartPriceLine> lines,
            Guid? paymentMethodId = null, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<EngagementDiscountReservationResult> ReserveDiscountsAsync(
            Guid orderId, Guid customerId, IReadOnlyList<Guid> customerCategoryIds,
            IReadOnlyList<Guid> storeCategoryIds, Guid paymentMethodId, IReadOnlyList<string> couponCodes,
            IReadOnlyList<EngagementCartPriceLine> lines, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();
    }

    private sealed class UnusedInventoryApi : IInventoryAvailabilityApi
    {
        public Task<IReadOnlyDictionary<Guid, bool>> GetPositiveStockMapAsync(
            Guid storeId,
            IReadOnlyList<InventoryBranchProductScope> branchProducts,
            CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();
    }
}
