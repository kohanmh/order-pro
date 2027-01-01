using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Catalog.PublicApi;
using OrderPro.Modules.Customers.PublicApi;
using OrderPro.Modules.Engagement.PublicApi;
using OrderPro.Modules.Ordering.Application.Abstractions.Catalog;
using OrderPro.Modules.Ordering.Application.Carts;
using OrderPro.Modules.Ordering.Application.Carts.Queries.GetCart;

namespace OrderPro.Modules.Ordering.UnitTests.Carts;

public sealed class Phase7CartDisplayReproductionTests
{
    private static readonly Guid UserId = Guid.Parse("10000000-0000-0000-0000-000000000001");
    private static readonly Guid CustomerId = Guid.Parse("10000000-0000-0000-0000-000000000002");
    private static readonly Guid StoreId = Guid.Parse("10000000-0000-0000-0000-000000000003");
    private static readonly Guid ProductId = Guid.Parse("20000000-0000-0000-0000-000000000001");
    private static readonly Guid ItemId = Guid.Parse("30000000-0000-0000-0000-000000000001");

    [Fact]
    public async Task Failed_catalog_facts_keep_the_stored_discount_and_tax()
    {
        CartResponse cart = PricedCart();
        var catalog = new CountingCatalog(failBatch: true);
        var engagement = new CountingEngagement();

        CartResponse priced = await CartDisplayPriceApplier.ApplyCartAsync(
            cart, catalog, new Audience(), engagement, UserId, "token", CancellationToken.None);

        Assert.False(priced.PricingComplete);
        Assert.Equal(1_500, priced.DiscountMinorUnits);
        Assert.Equal(990, priced.TaxMinorUnits);
        Assert.Equal(11_490, priced.TotalMinorUnits);
        Assert.Equal(0, catalog.SingleCalls);
        Assert.Equal(0, engagement.PriceCartCalls);
    }

    [Fact]
    public async Task Successful_price_cart_does_not_call_preview_or_quote_again()
    {
        var engagement = new CountingEngagement { PriceCartSucceeds = true, QuoteAmount = 480 };
        CartResponse priced = await CartDisplayPriceApplier.ApplyCartAsync(
            UnpricedCart(), new CountingCatalog(), new Audience(), engagement,
            UserId, "token", CancellationToken.None);

        Assert.True(priced.PricingComplete);
        Assert.Equal(1, engagement.PriceCartCalls);
        Assert.Equal(0, engagement.PreviewCalls);
        Assert.Equal(0, engagement.QuoteCalls);
        Assert.Equal(4m, priced.VendorBranches[0].Items[0].Price.CurrentMarginPercent);
        Assert.NotEqual(8m, priced.VendorBranches[0].Items[0].Price.CurrentMarginPercent);
    }

    [Fact]
    public async Task Missing_quote_recovers_only_the_quote_and_keeps_the_quoted_percent()
    {
        var engagement = new CountingEngagement { PriceCartSucceeds = true, QuoteAmount = null, RecoveredQuoteAmount = 480 };
        CartResponse priced = await CartDisplayPriceApplier.ApplyCartAsync(
            UnpricedCart(), new CountingCatalog(), new Audience(), engagement,
            UserId, "token", CancellationToken.None);

        Assert.True(priced.PricingComplete);
        Assert.Equal(0, engagement.PreviewCalls);
        Assert.Equal(1, engagement.QuoteCalls);
        Assert.Equal(4m, priced.VendorBranches[0].Items[0].Price.CurrentMarginPercent);
        Assert.NotEqual(8m, priced.VendorBranches[0].Items[0].Price.CurrentMarginPercent);
    }

    [Fact]
    public async Task Missing_quote_that_cannot_be_recovered_keeps_the_stored_discount()
    {
        var engagement = new CountingEngagement
        {
            PriceCartSucceeds = true,
            QuoteAmount = null,
            QuoteSucceeds = false
        };
        CartResponse cart = PricedCart();
        CartResponse priced = await CartDisplayPriceApplier.ApplyCartAsync(
            cart, new CountingCatalog(), new Audience(), engagement,
            UserId, "token", CancellationToken.None);

        Assert.False(priced.PricingComplete);
        Assert.Equal(0, engagement.PreviewCalls);
        Assert.Equal(1, engagement.QuoteCalls);
        Assert.NotEqual(8m, priced.VendorBranches[0].Items[0].Price.CurrentMarginPercent);
        Assert.Equal(cart.DiscountMinorUnits, priced.DiscountMinorUnits);
    }

    [Fact]
    public async Task Failed_quote_after_preview_does_not_apply_the_preview_percent()
    {
        var engagement = new CountingEngagement
        {
            PriceCartSucceeds = false,
            PreviewSucceeds = true,
            QuoteSucceeds = false
        };
        CartResponse cart = PricedCart();
        CartResponse priced = await CartDisplayPriceApplier.ApplyCartAsync(
            cart, new CountingCatalog(), new Audience(), engagement,
            UserId, "token", CancellationToken.None);

        Assert.False(priced.PricingComplete);
        Assert.NotEqual(8m, priced.VendorBranches[0].Items[0].Price.CurrentMarginPercent);
        Assert.Equal(cart.DiscountMinorUnits, priced.DiscountMinorUnits);
        Assert.Equal(1, engagement.PreviewCalls);
        Assert.Equal(1, engagement.QuoteCalls);
    }

    [Fact]
    public async Task Eighteen_line_cart_reads_facts_and_price_cart_once()
    {
        var catalog = new CountingCatalog();
        var engagement = new CountingEngagement { PriceCartSucceeds = true, QuoteAmount = 0 };
        CartResponse priced = await CartDisplayPriceApplier.ApplyCartAsync(
            EighteenLineCart(), catalog, new Audience(), engagement,
            UserId, "token", CancellationToken.None);

        Assert.True(priced.PricingComplete);
        Assert.Equal(1, catalog.BatchCalls);
        Assert.Equal(0, catalog.SingleCalls);
        Assert.Equal(18, catalog.LastBatchSize);
        Assert.Equal(1, engagement.PriceCartCalls);
        Assert.Equal(0, engagement.PreviewCalls);
        Assert.Equal(0, engagement.QuoteCalls);
    }

    private static CartResponse PricedCart() => CartWith(
        1_500, 990, 11_490,
        [Item(ItemId, ProductId, 12, 1_000)]);

    private static CartResponse UnpricedCart() => CartWith(
        0, 0, 12_000,
        [Item(ItemId, ProductId, 12, 1_000)]);

    private static CartResponse EighteenLineCart()
    {
        CartItemResponse[] items =
        [
            .. Enumerable.Range(0, 18).Select(index => Item(
                Guid.Parse($"30000000-0000-0000-0000-{index + 1:D12}"),
                Guid.Parse($"20000000-0000-0000-0000-{index + 1:D12}"),
                1,
                1_000))
        ];
        return CartWith(0, 0, 18_000, items);
    }

    private static CartItemResponse Item(Guid itemId, Guid productId, int quantity, long unit) =>
        new(
            itemId,
            new CartProductRef(productId, "Goods"),
            Guid.Parse("40000000-0000-0000-0000-000000000001"),
            new CartPriceRef(Guid.Empty, unit),
            quantity,
            1,
            1000,
            1,
            1,
            unit,
            unit * quantity,
            "IRR",
            DateTime.UnixEpoch,
            DateTime.UnixEpoch,
            null,
            "1");

    private static CartResponse CartWith(long discount, long tax, long total, CartItemResponse[] items) =>
        new(
            Guid.Parse("50000000-0000-0000-0000-000000000001"),
            CustomerId,
            StoreId,
            [],
            items.Sum(item => item.TotalMinorUnits),
            discount,
            total,
            "IRR",
            "1",
            false,
            [
                new CartVendorBranchResponse(
                    Guid.Parse("60000000-0000-0000-0000-000000000001"),
                    "Vendor",
                    Guid.Parse("60000000-0000-0000-0000-000000000002"),
                    "Branch",
                    items,
                    items.Sum(item => item.TotalMinorUnits),
                    discount,
                    tax,
                    total)
            ],
            TaxMinorUnits: tax,
            PricingComplete: true);

    private sealed class CountingCatalog(bool failBatch = false) : ICatalogQueryApi
    {
        public int BatchCalls { get; private set; }
        public int SingleCalls { get; private set; }
        public int LastBatchSize { get; private set; }

        public Task<Result<IReadOnlyList<CatalogProductDiscountFacts>>> GetProductDiscountFactsManyAsync(
            IReadOnlyList<Guid> productIds, Guid customerId, Guid storeId, Guid userId, CancellationToken cancellationToken = default)
        {
            BatchCalls++;
            LastBatchSize = productIds.Count;
            if (failBatch)
            {
                return Task.FromResult(Result.Failure<IReadOnlyList<CatalogProductDiscountFacts>>(
                    Error.Problem("Ordering.CatalogFactsFailed", "catalog failed")));
            }

            IReadOnlyList<CatalogProductDiscountFacts> facts =
            [
                .. productIds.Select(id => new CatalogProductDiscountFacts(
                    id, "Goods", "SKU", "piece", 1, 1000, 1, 1, 9m, [], null, null))
            ];
            return Task.FromResult(Result.Success(facts));
        }

        public Task<Result<CatalogProductDiscountFacts>> GetProductDiscountFactsAsync(
            Guid productId, Guid customerId, Guid storeId, Guid userId, CancellationToken cancellationToken = default)
        {
            SingleCalls++;
            return Task.FromResult(Result.Failure<CatalogProductDiscountFacts>(
                Error.Problem("Ordering.CatalogFactsFailed", "catalog failed")));
        }

        public Task<IReadOnlyList<OrderPro.Modules.Catalog.PublicApi.CatalogProductLookupItem>> LookupProductsAsync(IReadOnlyCollection<Guid> productIds, CancellationToken cancellationToken = default) => throw new NotSupportedException();
    }

    private sealed class Audience : ICustomerStoreAccessApi, ICustomerDirectoryApi
    {
        public Task<CustomerDiscountAudienceLookup> GetDiscountAudienceAsync(
            Guid userId, Guid customerId, Guid? storeId, bool delegated = false, CancellationToken cancellationToken = default) =>
            Task.FromResult(new CustomerDiscountAudienceLookup(
                true,
                new CustomerDiscountAudience(customerId, storeId, [], [], null, null, "", "", "", "", "", "", "", "", "", "")));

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

    private sealed class CountingEngagement : IEngagementPricingApi, IEngagementReservationApi
    {
        public bool PriceCartSucceeds { get; init; }
        public bool PreviewSucceeds { get; init; } = true;
        public bool QuoteSucceeds { get; init; } = true;
        public long? QuoteAmount { get; init; } = 0;
        public long RecoveredQuoteAmount { get; init; } = 480;
        public int PriceCartCalls { get; private set; }
        public int PreviewCalls { get; private set; }
        public int QuoteCalls { get; private set; }

        public Task<EngagementCartPricingResult> PriceCartAsync(
            Guid? customerId, IReadOnlyList<Guid> customerCategoryIds, IReadOnlyList<Guid> storeCategoryIds,
            IReadOnlyList<string> couponCodes, IReadOnlyList<EngagementCartPriceLine> previewLines,
            IReadOnlyList<EngagementCartPriceLine> quoteLines, Guid? paymentMethodId = null, CancellationToken cancellationToken = default)
        {
            PriceCartCalls++;
            if (!PriceCartSucceeds)
            {
                return Task.FromResult(new EngagementCartPricingResult(false, [], null));
            }

            EngagementCartQuote? quote = QuoteAmount is long amount
                ? Quote(quoteLines, amount)
                : null;
            return Task.FromResult(new EngagementCartPricingResult(true, Previews(previewLines), quote));
        }

        public Task<EngagementCartPricingResult> PreviewCartPricesAsync(
            Guid? customerId, IReadOnlyList<Guid> customerCategoryIds, IReadOnlyList<Guid> storeCategoryIds,
            IReadOnlyList<EngagementCartPriceLine> lines, CancellationToken cancellationToken = default)
        {
            PreviewCalls++;
            return Task.FromResult(PreviewSucceeds
                ? new EngagementCartPricingResult(true, Previews(lines), null)
                : new EngagementCartPricingResult(false, [], null));
        }

        public Task<EngagementCartPricingResult> QuoteCartAsync(
            Guid customerId, IReadOnlyList<Guid> customerCategoryIds, IReadOnlyList<Guid> storeCategoryIds,
            IReadOnlyList<string> couponCodes, IReadOnlyList<EngagementCartPriceLine> lines,
            Guid? paymentMethodId = null, CancellationToken cancellationToken = default)
        {
            QuoteCalls++;
            return Task.FromResult(QuoteSucceeds
                ? new EngagementCartPricingResult(true, [], Quote(lines, RecoveredQuoteAmount))
                : new EngagementCartPricingResult(false, [], null));
        }

        private static EngagementCartPricePreview[] Previews(IReadOnlyList<EngagementCartPriceLine> lines) =>
        [
            .. lines.Select(line => new EngagementCartPricePreview(
                line.ProductId, 8m, 2, line.ItemId, 0, line.UnitPriceMinorUnits, 8m, line.Quantity, line.CorrelationId))
        ];

        private static EngagementCartQuote Quote(IReadOnlyList<EngagementCartPriceLine> lines, long amount)
        {
            long subtotal = lines.Sum(line => line.UnitPriceMinorUnits * line.Quantity);
            EngagementCartDiscountAllocation[] allocations =
            [
                .. lines.Select((line, index) => new EngagementCartDiscountAllocation(line.ItemId, index == 0 ? amount : 0))
            ];
            return new EngagementCartQuote(
                subtotal, amount, subtotal - amount,
                [new EngagementAppliedCartDiscount(lines[0].ProductId, "Volume", "", amount, 12, allocations)]);
        }

        public Task<IReadOnlyList<EngagementStaleReservation>> ListStaleReservationsAsync(DateTime olderThanUtc, int limit, DateTime? afterExpiresAtUtc = null, Guid? afterReservationId = null, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<EngagementReservationCommitResult> ReleaseReservationAsync(Guid reservationId, Guid orderId, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<EngagementReservationCommitResult> CommitReservationAsync(Guid reservationId, Guid orderId, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<bool> IsReservationCommittedAsync(Guid reservationId, Guid orderId, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<EngagementReservationRecoveryStatus> GetReservationRecoveryStatusAsync(Guid reservationId, Guid orderId, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<IReadOnlyList<EngagementPricePreviewResult>> PreviewProductPricesAsync(IReadOnlyList<EngagementPricePreviewItem> items, Guid? customerId, IReadOnlyList<Guid> customerCategoryIds, IReadOnlyList<Guid> storeCategoryIds, Guid? vendorId = null, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<EngagementDiscountReservationResult> ReserveDiscountsAsync(Guid orderId, Guid customerId, IReadOnlyList<Guid> customerCategoryIds, IReadOnlyList<Guid> storeCategoryIds, Guid paymentMethodId, IReadOnlyList<string> couponCodes, IReadOnlyList<EngagementCartPriceLine> lines, CancellationToken cancellationToken = default) => throw new NotSupportedException();
    }
}