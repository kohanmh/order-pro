using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Catalog.PublicApi;
using OrderPro.Modules.Customers.PublicApi;
using OrderPro.Modules.Engagement.PublicApi;
using OrderPro.Modules.Ordering.Application.Carts;
using OrderPro.Modules.Ordering.Application.Carts.Queries.GetCart;

namespace OrderPro.Modules.Ordering.UnitTests.CommerceBaseline;

public sealed class CommerceBaselineAllowedCartReadTests
{
    [Fact]
    public async Task Missing_catalog_facts_keep_cart_read_incomplete_instead_of_a_confirmed_zero_discount()
    {
        CartResponse cart = SampleCart();
        CartResponse priced = await CartDisplayPriceApplier.ApplyCartAsync(
            cart,
            new FailingCatalog(),
            new AudienceCustomers(),
            new UnusedEngagement(),
            CommerceBaselineFixtures.UserA,
            "token",
            CancellationToken.None);

        Assert.False(priced.PricingComplete);
        Assert.Equal(cart.DiscountMinorUnits, priced.DiscountMinorUnits);
        Assert.Equal(12_000, priced.VendorBranches.Single().Items.Single().TotalMinorUnits);
    }

    [Fact]
    public async Task Failed_audience_lookup_does_not_reprice_the_cart_as_a_public_or_zero_discount()
    {
        CartResponse cart = SampleCart() with { DiscountMinorUnits = 1_500, TotalMinorUnits = 10_500 };
        CartResponse priced = await CartDisplayPriceApplier.ApplyCartAsync(
            cart,
            new FactsCatalog(),
            new FailedAudienceCustomers(),
            new UnusedEngagement(),
            CommerceBaselineFixtures.UserA,
            "token",
            CancellationToken.None);

        Assert.False(priced.PricingComplete);
        Assert.Equal(1_500, priced.DiscountMinorUnits);
        Assert.Equal(10_500, priced.TotalMinorUnits);
    }

    [Fact]
    public void Cart_read_handler_sql_path_is_blocked_without_an_isolated_database()
    {
        Assert.Skip(
            "GetCartQueryHandler SQL read is blocked: no isolated local SQL Server is configured.");
    }

    private static CartResponse SampleCart()
    {
        var item = new CartItemResponse(
            Guid.Parse("a0000000-0000-4000-8000-000000000001"),
            new CartProductRef(CommerceBaselineFixtures.Product1, "P1"),
            CommerceBaselineFixtures.VendorProduct1,
            new CartPriceRef(CommerceBaselineFixtures.PriceCustomer, 1000),
            12,
            12,
            0,
            6,
            6,
            1000,
            12_000,
            "IRR",
            CommerceBaselineFixtures.ClockUtc,
            CommerceBaselineFixtures.ClockUtc.AddDays(-1),
            CommerceBaselineFixtures.ClockUtc.AddDays(1),
            "v1");
        return new CartResponse(
            Guid.Parse("a0000000-0000-4000-8000-000000000002"),
            CommerceBaselineFixtures.CustomerA,
            CommerceBaselineFixtures.Store1,
            [],
            12_000,
            0,
            12_000,
            "IRR",
            "v1",
            false,
            [
                new CartVendorBranchResponse(
                    CommerceBaselineFixtures.CompanyA,
                    "CompanyA",
                    CommerceBaselineFixtures.BranchA1,
                    "A1",
                    [item],
                    12_000,
                    0,
                    0,
                    12_000)
            ]);
    }

    private sealed class FailingCatalog : ICatalogQueryApi
    {
        public Task<Result<CatalogProductDiscountFacts>> GetProductDiscountFactsAsync(
            Guid productId, Guid customerId, Guid storeId, Guid userId, CancellationToken cancellationToken = default) =>
            Task.FromResult(Result.Failure<CatalogProductDiscountFacts>(
                Error.Problem("Ordering.CatalogFactsFailed", "دریافت اطلاعات تخفیف از کاتالوگ با خطا مواجه شد.")));

        public Task<Result<IReadOnlyList<CatalogProductDiscountFacts>>> GetProductDiscountFactsManyAsync(
            IReadOnlyList<Guid> productIds, Guid customerId, Guid storeId, Guid userId, CancellationToken cancellationToken = default) =>
            Task.FromResult(Result.Failure<IReadOnlyList<CatalogProductDiscountFacts>>(
                Error.Problem("Ordering.CatalogFactsFailed", "دریافت اطلاعات تخفیف از کاتالوگ با خطا مواجه شد.")));

        public Task<IReadOnlyList<CatalogProductLookupItem>> LookupProductsAsync(IReadOnlyCollection<Guid> productIds, CancellationToken cancellationToken = default) => throw new NotSupportedException();
    }

    private sealed class AudienceCustomers : ICustomerStoreAccessApi, ICustomerDirectoryApi
    {
        public Task<CustomerDiscountAudienceLookup> GetDiscountAudienceAsync(
            Guid userId, Guid customerId, Guid? storeId, bool delegated = false, CancellationToken cancellationToken = default) =>
            Task.FromResult(new CustomerDiscountAudienceLookup(
                true,
                new CustomerDiscountAudience(
                    customerId, storeId, [], [], null, null, "", "", "", "", "", "", "", "", "", "")));

        public Task<IReadOnlyList<Guid>> GetStoreVendorBranchIdsAsync(Guid storeId, CancellationToken cancellationToken = default) => Task.FromResult<IReadOnlyList<Guid>>([]);
        public Task<bool> IsVendorAssignedToStoreAsync(Guid storeId, Guid vendorId, CancellationToken cancellationToken = default) => Task.FromResult(false);
        public Task<bool> IsStoreAccessibleAsync(Guid userId, Guid customerId, Guid storeId, CancellationToken cancellationToken = default) => Task.FromResult(false);
        public Task<CustomerStorefrontAudienceLookup> GetStorefrontAudienceAsync(Guid userId, Guid customerId, Guid storeId, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<IReadOnlyList<Guid>> GetAssignedCustomerCategoryIdsAsync(Guid customerId, CancellationToken cancellationToken = default) => Task.FromResult<IReadOnlyList<Guid>>([]);
        public Task<IReadOnlyList<Guid>> GetAssignedStoreCategoryIdsAsync(Guid storeId, CancellationToken cancellationToken = default) => Task.FromResult<IReadOnlyList<Guid>>([]);
        public Task<IReadOnlyDictionary<Guid, string>> GetCustomerNamesAsync(IReadOnlyList<Guid> customerIds, CancellationToken cancellationToken = default) => Task.FromResult<IReadOnlyDictionary<Guid, string>>(new Dictionary<Guid, string>());
        public Task<IReadOnlyDictionary<Guid, string>> GetCustomerCategoryNamesAsync(IReadOnlyList<Guid> customerCategoryIds, CancellationToken cancellationToken = default) => Task.FromResult<IReadOnlyDictionary<Guid, string>>(new Dictionary<Guid, string>());
        public Task<IReadOnlyDictionary<Guid, string>> GetStoreCategoryNamesAsync(IReadOnlyList<Guid> storeCategoryIds, CancellationToken cancellationToken = default) => Task.FromResult<IReadOnlyDictionary<Guid, string>>(new Dictionary<Guid, string>());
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
        Task<Result<CustomerDiscountCategories>> ICustomerStoreAccessApi.GetDiscountCategoriesAsync(Guid userId, Guid customerId, Guid? storeId, CancellationToken cancellationToken) => throw new NotSupportedException();
        Task<VendorBranchAccessRequestStatus?> ICustomerStoreAccessApi.GetLatestVendorBranchAccessRequestStatusAsync(Guid storeId, Guid customerId, Guid vendorId, CancellationToken cancellationToken) => throw new NotSupportedException();
        Task<Result<IReadOnlyList<CustomerOrderableBranch>>> ICustomerStoreAccessApi.GetOrderableBranchesAsync(Guid userId, Guid customerId, Guid storeId, bool delegated, CancellationToken cancellationToken) => throw new NotSupportedException();
        Task<Result<IReadOnlyList<Guid>>> ICustomerStoreAccessApi.GetOrderableVendorBranchIdsAsync(Guid userId, Guid customerId, Guid storeId, bool delegated, CancellationToken cancellationToken) => throw new NotSupportedException();
        Task<Result<CustomerStorefrontAudience>> ICustomerStoreAccessApi.GetStorefrontAudienceForUserAsync(Guid userId, Guid customerId, Guid storeId, CancellationToken cancellationToken) => throw new NotSupportedException();
        Task<Result<VendorBranchAccessRequestStatus?>> ICustomerStoreAccessApi.LookupVendorBranchAccessRequestStatusAsync(Guid storeId, Guid customerId, Guid vendorId, CancellationToken cancellationToken) => throw new NotSupportedException();
        Task<Result<bool>> ICustomerStoreAccessApi.ValidateActiveResourceScopeAsync(Guid customerId, Guid? storeId, CancellationToken cancellationToken) => throw new NotSupportedException();
    }

    private sealed class FactsCatalog : ICatalogQueryApi
    {
        public Task<Result<CatalogProductDiscountFacts>> GetProductDiscountFactsAsync(
            Guid productId, Guid customerId, Guid storeId, Guid userId, CancellationToken cancellationToken = default) =>
            Task.FromResult(Result.Success(new CatalogProductDiscountFacts(
                productId, "P1", "SKU", "عدد", 1, 100, 1, 12, 0m, [], null, null, CommerceBaselineFixtures.CompanyA)));

        public Task<IReadOnlyList<CatalogProductLookupItem>> LookupProductsAsync(IReadOnlyCollection<Guid> productIds, CancellationToken cancellationToken = default) => throw new NotSupportedException();
    }

    private sealed class FailedAudienceCustomers : ICustomerStoreAccessApi, ICustomerDirectoryApi
    {
        public Task<CustomerDiscountAudienceLookup> GetDiscountAudienceAsync(
            Guid userId, Guid customerId, Guid? storeId, bool delegated = false, CancellationToken cancellationToken = default) =>
            Task.FromResult(new CustomerDiscountAudienceLookup(false, null));

        public Task<IReadOnlyList<Guid>> GetStoreVendorBranchIdsAsync(Guid storeId, CancellationToken cancellationToken = default) => Task.FromResult<IReadOnlyList<Guid>>([]);
        public Task<bool> IsVendorAssignedToStoreAsync(Guid storeId, Guid vendorId, CancellationToken cancellationToken = default) => Task.FromResult(false);
        public Task<bool> IsStoreAccessibleAsync(Guid userId, Guid customerId, Guid storeId, CancellationToken cancellationToken = default) => Task.FromResult(false);
        public Task<CustomerStorefrontAudienceLookup> GetStorefrontAudienceAsync(Guid userId, Guid customerId, Guid storeId, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<IReadOnlyList<Guid>> GetAssignedCustomerCategoryIdsAsync(Guid customerId, CancellationToken cancellationToken = default) => Task.FromResult<IReadOnlyList<Guid>>([]);
        public Task<IReadOnlyList<Guid>> GetAssignedStoreCategoryIdsAsync(Guid storeId, CancellationToken cancellationToken = default) => Task.FromResult<IReadOnlyList<Guid>>([]);
        public Task<IReadOnlyDictionary<Guid, string>> GetCustomerNamesAsync(IReadOnlyList<Guid> customerIds, CancellationToken cancellationToken = default) => Task.FromResult<IReadOnlyDictionary<Guid, string>>(new Dictionary<Guid, string>());
        public Task<IReadOnlyDictionary<Guid, string>> GetCustomerCategoryNamesAsync(IReadOnlyList<Guid> customerCategoryIds, CancellationToken cancellationToken = default) => Task.FromResult<IReadOnlyDictionary<Guid, string>>(new Dictionary<Guid, string>());
        public Task<IReadOnlyDictionary<Guid, string>> GetStoreCategoryNamesAsync(IReadOnlyList<Guid> storeCategoryIds, CancellationToken cancellationToken = default) => Task.FromResult<IReadOnlyDictionary<Guid, string>>(new Dictionary<Guid, string>());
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
        Task<Result<CustomerDiscountCategories>> ICustomerStoreAccessApi.GetDiscountCategoriesAsync(Guid userId, Guid customerId, Guid? storeId, CancellationToken cancellationToken) => throw new NotSupportedException();
        Task<VendorBranchAccessRequestStatus?> ICustomerStoreAccessApi.GetLatestVendorBranchAccessRequestStatusAsync(Guid storeId, Guid customerId, Guid vendorId, CancellationToken cancellationToken) => throw new NotSupportedException();
        Task<Result<IReadOnlyList<CustomerOrderableBranch>>> ICustomerStoreAccessApi.GetOrderableBranchesAsync(Guid userId, Guid customerId, Guid storeId, bool delegated, CancellationToken cancellationToken) => throw new NotSupportedException();
        Task<Result<IReadOnlyList<Guid>>> ICustomerStoreAccessApi.GetOrderableVendorBranchIdsAsync(Guid userId, Guid customerId, Guid storeId, bool delegated, CancellationToken cancellationToken) => throw new NotSupportedException();
        Task<Result<CustomerStorefrontAudience>> ICustomerStoreAccessApi.GetStorefrontAudienceForUserAsync(Guid userId, Guid customerId, Guid storeId, CancellationToken cancellationToken) => throw new NotSupportedException();
        Task<Result<VendorBranchAccessRequestStatus?>> ICustomerStoreAccessApi.LookupVendorBranchAccessRequestStatusAsync(Guid storeId, Guid customerId, Guid vendorId, CancellationToken cancellationToken) => throw new NotSupportedException();
        Task<Result<bool>> ICustomerStoreAccessApi.ValidateActiveResourceScopeAsync(Guid customerId, Guid? storeId, CancellationToken cancellationToken) => throw new NotSupportedException();
    }

    private sealed class UnusedEngagement : IEngagementPricingApi, IEngagementReservationApi
    {
        public Task<IReadOnlyList<EngagementStaleReservation>> ListStaleReservationsAsync(DateTime olderThanUtc, int limit, DateTime? afterExpiresAtUtc = null, Guid? afterReservationId = null, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<EngagementReservationCommitResult> ReleaseReservationAsync(Guid reservationId, Guid orderId, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<EngagementReservationCommitResult> CommitReservationAsync(Guid reservationId, Guid orderId, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<bool> IsReservationCommittedAsync(Guid reservationId, Guid orderId, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<EngagementReservationRecoveryStatus> GetReservationRecoveryStatusAsync(Guid reservationId, Guid orderId, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<IReadOnlyList<EngagementPricePreviewResult>> PreviewProductPricesAsync(IReadOnlyList<EngagementPricePreviewItem> items, Guid? customerId, IReadOnlyList<Guid> customerCategoryIds, IReadOnlyList<Guid> storeCategoryIds, Guid? vendorId = null, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<EngagementCartPricingResult> PriceCartAsync(Guid? customerId, IReadOnlyList<Guid> customerCategoryIds, IReadOnlyList<Guid> storeCategoryIds, IReadOnlyList<string> couponCodes, IReadOnlyList<EngagementCartPriceLine> previewLines, IReadOnlyList<EngagementCartPriceLine> quoteLines, Guid? paymentMethodId = null, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<EngagementCartPricingResult> PreviewCartPricesAsync(Guid? customerId, IReadOnlyList<Guid> customerCategoryIds, IReadOnlyList<Guid> storeCategoryIds, IReadOnlyList<EngagementCartPriceLine> lines, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<EngagementCartPricingResult> QuoteCartAsync(Guid customerId, IReadOnlyList<Guid> customerCategoryIds, IReadOnlyList<Guid> storeCategoryIds, IReadOnlyList<string> couponCodes, IReadOnlyList<EngagementCartPriceLine> lines, Guid? paymentMethodId = null, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<EngagementDiscountReservationResult> ReserveDiscountsAsync(Guid orderId, Guid customerId, IReadOnlyList<Guid> customerCategoryIds, IReadOnlyList<Guid> storeCategoryIds, Guid paymentMethodId, IReadOnlyList<string> couponCodes, IReadOnlyList<EngagementCartPriceLine> lines, CancellationToken cancellationToken = default) => throw new NotSupportedException();
    }
}
