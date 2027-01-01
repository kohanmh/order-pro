using Microsoft.Extensions.Logging.Abstractions;
using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Catalog.PublicApi;
using OrderPro.Modules.Customers.PublicApi;
using OrderPro.Modules.Engagement.PublicApi;
using OrderPro.Modules.Ordering.Application.Abstractions.Data;
using OrderPro.Modules.Ordering.Application.Carts;
using OrderPro.Modules.Ordering.Application.Carts.Commands.SetCartCoupons;
using OrderPro.Modules.Ordering.Application.Carts.Queries.GetCart;
using OrderPro.Modules.Ordering.Domain;
using OrderPro.Modules.Ordering.Domain.Carts;
using OrderPro.Modules.Ordering.Domain.Carts.CartItems;
using OrderPro.Modules.Ordering.Domain.Carts.CartVolumeGiftChoices;
using OrderPro.Modules.Ordering.Domain.RoutingOperations;
using OrderPro.Modules.Pricing.PublicApi;

namespace OrderPro.Modules.Ordering.UnitTests.Carts;

public sealed class Phase7CouponCartResponseTests
{
    private static readonly DateTime At = new(2026, 12, 29, 0, 0, 0, DateTimeKind.Utc);
    private static readonly Guid UserId = Guid.Parse("10000000-0000-0000-0000-000000000001");
    private static readonly Guid CustomerId = Guid.Parse("10000000-0000-0000-0000-000000000002");
    private static readonly Guid StoreId = Guid.Parse("10000000-0000-0000-0000-000000000003");
    private static readonly Guid ProductId = Guid.Parse("20000000-0000-0000-0000-000000000001");
    private static readonly Guid VendorId = Guid.Parse("20000000-0000-0000-0000-000000000002");
    private static readonly Guid BranchId = Guid.Parse("20000000-0000-0000-0000-000000000003");
    private static readonly byte[] Version = [1, 2, 3, 4];

    [Fact]
    public async Task Coupon_response_matches_a_fresh_read_of_the_same_version()
    {
        var session = Session.Create();
        Result<CartResponse> changed = await session.Set(["SAVE10"], "coupon-1");
        Assert.True(changed.IsSuccess);
        Assert.Contains("SAVE10", changed.Value.CouponCodes);
        Assert.True(changed.Value.PricingComplete);
        Assert.Equal(12, changed.Value.VendorBranches.Single().Items.Single().Quantity);
        Assert.Equal(1, session.Engagement.PriceCartCalls);
        Assert.Equal(0, session.Engagement.PreviewCalls);
        Assert.Equal(0, session.Engagement.QuoteCalls);

        CartResponse fresh = await session.ReadAsync();
        Assert.Equal(fresh.RowVersion, changed.Value.RowVersion);
        Assert.Equal(fresh.DiscountMinorUnits, changed.Value.DiscountMinorUnits);
        Assert.Equal(fresh.TaxMinorUnits, changed.Value.TaxMinorUnits);
        Assert.Equal(fresh.TotalMinorUnits, changed.Value.TotalMinorUnits);
        Assert.Equal(
            fresh.VendorBranches[0].Items[0].Price.CurrentMarginPercent,
            changed.Value.VendorBranches[0].Items[0].Price.CurrentMarginPercent);
        Assert.Equal(2, session.Engagement.PriceCartCalls);
    }

    [Fact]
    public async Task Same_coupon_key_replays_the_priced_cart_and_different_codes_conflict()
    {
        var session = Session.Create();
        Result<CartResponse> first = await session.Set(["SAVE10"], "coupon-2");
        Result<CartResponse> replay = await session.Set(["SAVE10"], "coupon-2");
        Result<CartResponse> conflict = await session.Set(["OTHER"], "coupon-2");

        Assert.True(first.IsSuccess);
        Assert.True(replay.IsSuccess);
        Assert.True(replay.Value.Replayed);
        Assert.Equal(first.Value.DiscountMinorUnits, replay.Value.DiscountMinorUnits);
        Assert.True(conflict.IsFailure);
        Assert.Equal(OrderingErrors.IdempotencyConflict.Code, conflict.Error.Code);
        Assert.Equal(["SAVE10"], session.Cart.CouponCodes.Split(',', StringSplitOptions.RemoveEmptyEntries));
    }

    private sealed class Session
    {
        public required Cart Cart { get; init; }
        public required CountingEngagement Engagement { get; init; }
        public SetCartCouponsCommandHandler handler = null!;

        public static Session Create()
        {
            Cart cart = Cart.Create(UserId, CustomerId, StoreId, At).Value;
            cart.AddItem(CartItem.Create(
                cart.Id, ProductId, Guid.Parse("20000000-0000-0000-0000-000000000004"),
                VendorId, BranchId, Guid.Parse("20000000-0000-0000-0000-000000000005"),
                12, 1000, "IRR", At, At, null).Value);
            typeof(Cart).GetProperty(nameof(Cart.RowVersion))!.SetValue(cart, Version);
            var engagement = new CountingEngagement();
            var session = new Session
            {
                Cart = cart,
                Engagement = engagement,
                handler = null!
            };
            session.handler = new SetCartCouponsCommandHandler(
                new MemoryCarts(cart),
                OrderingIdempotencyFixture.Create(),
                new FactsCatalog(),
                new BranchPricing(),
                new Audience(),
                engagement,
                new MemoryUnitOfWork(),
                new FixedClock(),
                NullLogger<SetCartCouponsCommandHandler>.Instance);
            return session;
        }

        public Task<Result<CartResponse>> Set(string[] codes, string key) =>
            handler.Handle(
                new SetCartCouponsCommand(UserId, Cart.Id, codes, Convert.ToBase64String(Version), key, "token"),
                CancellationToken.None);

        public async Task<CartResponse> ReadAsync()
        {
            CartResponse snapshot = CartResponseFactory.Create(Cart, Cart.Items.ToArray(), false);
            return await CartDisplayPriceApplier.ApplyCartAsync(
                snapshot, new FactsCatalog(), new Audience(), Engagement, UserId, "token", CancellationToken.None);
        }
    }

    private sealed class MemoryCarts(Cart cart) : ICartCommandRepository
    {
        public Task<bool> ExistsAsync(System.Linq.Expressions.Expression<Func<Cart, bool>> predicate, CancellationToken cancellationToken = default) => Task.FromResult(predicate.Compile()(cart));
        public void Delete(Cart entity) => throw new NotSupportedException();
        public Task<Cart?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default) => Task.FromResult<Cart?>(cart);
        public Task<Cart?> GetOwnedAsync(Guid userId, Guid id, CancellationToken cancellationToken = default) =>
            Task.FromResult<Cart?>(userId == cart.UserId && id == cart.Id ? cart : null);
        public Task<Cart?> GetByOwnerScopeAsync(Guid userId, Guid customerId, Guid? storeId, CancellationToken cancellationToken = default) => Task.FromResult<Cart?>(cart);
        public Task<IReadOnlyList<Cart>> ListOwnedAsync(Guid userId, CancellationToken cancellationToken = default) => Task.FromResult<IReadOnlyList<Cart>>([cart]);
        public Task<CartItem?> GetItemAsync(Guid cartId, Guid itemId, CancellationToken cancellationToken = default) => Task.FromResult(cart.Items.FirstOrDefault(item => item.Id == itemId));
        public Task<CartItem?> GetItemByOfferAsync(Guid cartId, Guid productId, Guid? vendorBranchId, CancellationToken cancellationToken = default) => Task.FromResult(cart.Items.FirstOrDefault());
        public Task<CartItem?> GetItemByVendorProductAsync(Guid cartId, Guid vendorProductId, CancellationToken cancellationToken = default) => Task.FromResult(cart.Items.FirstOrDefault());
        public Task<IReadOnlyList<CartItem>> ListItemsAsync(Guid cartId, CancellationToken cancellationToken = default) => Task.FromResult<IReadOnlyList<CartItem>>([.. cart.Items]);
        public void Add(Cart cart) { }
        public void InsertItem(CartItem item) => cart.AddItem(item);
        public void RemoveItem(CartItem item) => cart.RemoveItem(item);
        public void RemoveItems(IEnumerable<CartItem> items) { }
        public Task<IReadOnlyList<CartVolumeGiftChoice>> ListVolumeGiftChoicesAsync(Guid cartId, Guid vendorBranchId, CancellationToken cancellationToken = default) => Task.FromResult<IReadOnlyList<CartVolumeGiftChoice>>([]);
        public void UpsertVolumeGiftChoice(CartVolumeGiftChoice choice) { }
    }

private sealed class MemoryUnitOfWork : IUnitOfWork
    {
        public Task SaveChangesAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
        public void ReleaseCommittedTracking() { }
        public Task<Result> SaveAsync(Error concurrencyError, Error conflictError, CancellationToken cancellationToken = default) => Task.FromResult(Result.Success());
        public Task<Result<T>> ExecuteSerializableAsync<T>(Func<CancellationToken, Task<Result<T>>> action, Error concurrencyError, Error conflictError, CancellationToken cancellationToken = default) => action(cancellationToken);
        public Task<Result> ExecuteSerializableAsync(Func<CancellationToken, Task<Result>> action, Error concurrencyError, Error conflictError, CancellationToken cancellationToken = default) => action(cancellationToken);
    }

    private sealed class FixedClock : IDateTimeProvider
    {
        public DateTime UtcNow => At;
        public DateTime Now => At;
    }

    private sealed class FactsCatalog : ICatalogQueryApi
    {
        public Task<Result<CatalogProductDiscountFacts>> GetProductDiscountFactsAsync(
            Guid productId, Guid customerId, Guid storeId, Guid userId, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<Result<IReadOnlyList<CatalogProductDiscountFacts>>> GetProductDiscountFactsManyAsync(
            IReadOnlyList<Guid> productIds, Guid customerId, Guid storeId, Guid userId, CancellationToken cancellationToken = default) =>
            Task.FromResult(Result.Success<IReadOnlyList<CatalogProductDiscountFacts>>(
                [.. productIds.Select(id => new CatalogProductDiscountFacts(id, "Goods", "SKU", "piece", 1, 1000, 1, 1, 9m, [], null, null))]));
        public Task<IReadOnlyList<CatalogProductLookupItem>> LookupProductsAsync(IReadOnlyCollection<Guid> productIds, CancellationToken cancellationToken = default) => throw new NotSupportedException();
    }

    private sealed class BranchPricing : IPricingQueryApi
    {
        public Task<IReadOnlyList<PricingVendorListPrice>> GetVendorListPricesAsync(IReadOnlyList<PricingVendorListPriceItem> items, Guid? vendorId = null, Guid? customerId = null, Guid? storeId = null, Guid userId = default, bool isVisitorSession = false, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<IReadOnlyList<PricingVendorListPrice>> GetVendorListPricesAsync(IReadOnlyList<PricingVendorListPriceItem> items, Guid? vendorId, Guid? customerId, Guid? storeId, IReadOnlyCollection<Guid> allowedVendorBranchIds, Guid userId = default, bool isVisitorSession = false, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<IReadOnlyList<Guid>> GetActiveProductIdsForBranchesAsync(IReadOnlyCollection<Guid> vendorBranchIds, IReadOnlyCollection<Guid> productIds, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<IReadOnlyList<Guid>> GetActiveProductIdsForVendorAsync(Guid vendorId, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<IReadOnlyList<PricingActiveBranchProduct>> GetActiveVendorOffersAsync(Guid vendorId, IReadOnlyCollection<Guid> productIds, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<PricingBranchProductIdsLookup> GetActiveProductIdsForBranchAsync(Guid vendorBranchId, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<IReadOnlyList<PricingActiveBranchProduct>> GetActiveBranchProductsAsync(IReadOnlyCollection<Guid> vendorBranchIds, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<IReadOnlyList<PricingActiveBranchProduct>> GetActiveBranchProductsAsync(IReadOnlyCollection<Guid> vendorBranchIds, IReadOnlyCollection<Guid> productIds, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<IReadOnlyList<PricingVendorBranchLookup>> LookupVendorBranchesAsync(IReadOnlyCollection<Guid> vendorBranchIds, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<PricingVendorBranchLookup>>([new(BranchId, "Branch", "branch", VendorId, "Vendor", true)]);
        public Task<IReadOnlyList<VendorLookup>> GetVendorsAsync(CancellationToken cancellationToken = default) => throw new NotSupportedException();
    }

    private sealed class Audience : ICustomerStoreAccessApi, ICustomerDirectoryApi
    {
        public Task<CustomerDiscountAudienceLookup> GetDiscountAudienceAsync(Guid userId, Guid customerId, Guid? storeId, bool delegated = false, CancellationToken cancellationToken = default) =>
            Task.FromResult(new CustomerDiscountAudienceLookup(true, new CustomerDiscountAudience(customerId, storeId, [], [], null, null, "", "", "", "", "", "", "", "", "", "")));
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
        public int PriceCartCalls { get; private set; }
        public int PreviewCalls { get; private set; }
        public int QuoteCalls { get; private set; }
        public Task<EngagementCartPricingResult> PriceCartAsync(Guid? customerId, IReadOnlyList<Guid> customerCategoryIds, IReadOnlyList<Guid> storeCategoryIds, IReadOnlyList<string> couponCodes, IReadOnlyList<EngagementCartPriceLine> previewLines, IReadOnlyList<EngagementCartPriceLine> quoteLines, Guid? paymentMethodId = null, CancellationToken cancellationToken = default)
        {
            PriceCartCalls++;
            long subtotal = quoteLines.Sum(line => line.UnitPriceMinorUnits * line.Quantity);
            var allocation = new EngagementCartDiscountAllocation(quoteLines[0].ItemId, 480);
            return Task.FromResult(new EngagementCartPricingResult(
                true,
                [.. previewLines.Select(line => new EngagementCartPricePreview(line.ProductId, 8m, 2, line.ItemId, 0, line.UnitPriceMinorUnits, 8m, line.Quantity, line.CorrelationId))],
                new EngagementCartQuote(subtotal, 480, subtotal - 480, [new EngagementAppliedCartDiscount(ProductId, "Coupon", "SAVE10", 480, 12, [allocation])])));
        }
        public Task<EngagementCartPricingResult> PreviewCartPricesAsync(Guid? customerId, IReadOnlyList<Guid> customerCategoryIds, IReadOnlyList<Guid> storeCategoryIds, IReadOnlyList<EngagementCartPriceLine> lines, CancellationToken cancellationToken = default)
        {
            PreviewCalls++;
            throw new InvalidOperationException("preview");
        }
        public Task<EngagementCartPricingResult> QuoteCartAsync(Guid customerId, IReadOnlyList<Guid> customerCategoryIds, IReadOnlyList<Guid> storeCategoryIds, IReadOnlyList<string> couponCodes, IReadOnlyList<EngagementCartPriceLine> lines, Guid? paymentMethodId = null, CancellationToken cancellationToken = default)
        {
            QuoteCalls++;
            throw new InvalidOperationException("quote");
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