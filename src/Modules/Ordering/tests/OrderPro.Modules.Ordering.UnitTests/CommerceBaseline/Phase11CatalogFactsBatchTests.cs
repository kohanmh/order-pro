using Microsoft.Extensions.Logging.Abstractions;
using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Catalog.PublicApi;
using OrderPro.Modules.Customers.PublicApi;
using OrderPro.Modules.Engagement.PublicApi;
using OrderPro.Modules.Inventory.PublicApi;
using OrderPro.Modules.Ordering.Application.Abstractions.Data;
using OrderPro.Modules.Ordering.Application.Carts;
using OrderPro.Modules.Ordering.Application.Carts.Commands.AddProductsToCart;
using OrderPro.Modules.Ordering.Application.Carts.Commands.ValidateCartCoupon;
using OrderPro.Modules.Ordering.Application.Orders.Commands.ReorderOrder;
using OrderPro.Modules.Ordering.Domain.Carts;
using OrderPro.Modules.Ordering.Domain.Carts.CartItems;
using OrderPro.Modules.Ordering.Domain.Orders;
using OrderPro.Modules.Ordering.Domain.RoutingOperations;
using OrderPro.Modules.Pricing.PublicApi;

namespace OrderPro.Modules.Ordering.UnitTests.CommerceBaseline;

public sealed class Phase11CatalogFactsBatchTests
{
    private static readonly DateTime At = CommerceBaselineFixtures.ClockUtc;
    private static readonly Guid UserId = CommerceBaselineFixtures.UserA;
    private static readonly Guid CustomerId = CommerceBaselineFixtures.CustomerA;
    private static readonly Guid StoreId = CommerceBaselineFixtures.Store1;
    private static readonly Guid VendorId = CommerceBaselineFixtures.CompanyA;
    private static readonly Guid BranchId = CommerceBaselineFixtures.BranchA1;
    private static readonly Guid PriceId = CommerceBaselineFixtures.PriceCustomer;
    private static readonly byte[] Version = [1, 2, 3, 4];

    [Fact]
    public async Task Checkout_preflight_splits_101_catalog_facts_into_two_capped_batches()
    {
        Cart cart = CartWithLines(101);
        var catalog = new CapCatalog();
        Result<CheckoutContext> result = await CheckoutWorkflow.PrepareAsync(
            cart,
            cart.Items.ToArray(),
            new AudienceCustomers(),
            UserId,
            catalog,
            new OfferPricing(),
            "token",
            At,
            CancellationToken.None);

        Assert.True(result.IsSuccess, result.IsFailure ? result.Error.Code : null);
        Assert.Equal(101, result.Value.Facts.Count);
        Assert.Equal([100, 1], catalog.BatchSizes);
        Assert.Equal(0, catalog.SingleCalls);
    }

    [Fact]
    public async Task Coupon_validation_splits_101_catalog_facts_into_two_capped_batches()
    {
        Cart cart = CartWithLines(101);
        typeof(Cart).GetProperty(nameof(Cart.RowVersion))!.SetValue(cart, Version);
        var catalog = new CapCatalog();
        var handler = new ValidateCartCouponCommandHandler(
            new MemoryCarts(cart),
            OrderingIdempotencyFixture.Create(),
            new AudienceCustomers(),
            catalog,
            new SilentEngagement(),

            new OfferPricing(),
            new MemoryUnitOfWork(),
            new FixedClock(),
            NullLogger<ValidateCartCouponCommandHandler>.Instance);

        Result<CartCouponValidationResponse> result = await handler.Handle(
            new ValidateCartCouponCommand(UserId, "token", cart.Id, "SAVE10", Convert.ToBase64String(Version), "coupon-101"),
            CancellationToken.None);

        Assert.True(result.IsSuccess, result.IsFailure ? result.Error.Code : null);
        Assert.DoesNotContain(catalog.BatchSizes, size => size > 100);
        Assert.Equal([100, 1], catalog.BatchSizes);
        Assert.Equal(0, catalog.SingleCalls);
        Console.WriteLine($"phase11 coupon-101 factBatches={catalog.BatchSizes.Count} sizes={string.Join(',', catalog.BatchSizes)} singles={catalog.SingleCalls}");
    }

    [Fact]
    public async Task Checkout_stops_when_the_second_catalog_batch_fails()
    {
        Cart cart = CartWithLines(101);
        var catalog = new CapCatalog { FailOnBatchNumber = 2 };
        Result<CheckoutContext> result = await CheckoutWorkflow.PrepareAsync(
            cart,
            cart.Items.ToArray(),
            new AudienceCustomers(),
            UserId,
            catalog,
            new OfferPricing(),
            "token",
            At,
            CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("Catalog.FactsUnavailable", result.Error.Code);
        Assert.Equal([100, 1], catalog.BatchSizes);
        Assert.Equal(0, catalog.SingleCalls);
    }

    [Fact]
    public async Task Checkout_honors_cancellation_before_the_second_catalog_batch()
    {
        Cart cart = CartWithLines(101);
        using var canceled = new CancellationTokenSource();
        var catalog = new CapCatalog { CancelAfterFirstBatch = canceled };
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => CheckoutWorkflow.PrepareAsync(
            cart,
            cart.Items.ToArray(),
            new AudienceCustomers(),
            UserId,
            catalog,
            new OfferPricing(),
            "token",
            At,
            canceled.Token));
        Assert.Equal([100], catalog.BatchSizes);
    }

    [Fact]
    public async Task Reorder_loads_101_catalog_facts_in_capped_batches_without_single_fallback()
    {
        Order order = Order.Create(UserId, CustomerId, At, StoreId).Value;
        for (int index = 0; index < 101; index++)
        {
            Assert.True(order.AddLine(ProductId(index), VendorProductId(index), PriceId, 1, 1000, "IRR", At, At, null, BranchId).IsSuccess);
        }

        Cart cart = Cart.Create(UserId, CustomerId, StoreId, At).Value;
        var catalog = new CapCatalog();
        var handler = new ReorderOrderCommandHandler(
            new MemoryOrders(order),
            new MemoryCarts(cart),
            OrderingIdempotencyFixture.Create(),
            new AudienceCustomers(),
            new OfferPricing(),
            catalog,
            new OpenInventory(),
            new MemoryUnitOfWork(),
            new FixedClock());

        Result<ReorderResultResponse> result = await handler.Handle(
            new ReorderOrderCommand(UserId, "token", order.Id, StoreId, "reorder-101"),
            CancellationToken.None);

        Assert.True(result.IsSuccess, result.IsFailure ? result.Error.Code : null);
        Assert.Equal(101, result.Value.Added.Count);
        Assert.Equal([100, 1], catalog.BatchSizes);
        Assert.Equal(0, catalog.SingleCalls);
    }

    [Fact]
    public async Task Add_products_refetches_only_catalog_facts_omitted_by_a_successful_batch()
    {
        Cart cart = Cart.Create(UserId, CustomerId, StoreId, At).Value;
        var catalog = new CapCatalog { OmitLastFromSuccessfulBatch = true };
        var handler = new AddProductsToCartCommandHandler(
            new MemoryCarts(cart),
            OrderingIdempotencyFixture.Create(),
            new OfferPricing(),
            catalog,
            new OpenInventory(),
            new MemoryUnitOfWork(),
            new FixedClock());
        ProductCartLine[] lines = [.. Enumerable.Range(0, 100).Select(index => new ProductCartLine(ProductId(index), 1))];

        Result<ReorderResultResponse> result = await handler.Handle(
            new AddProductsToCartCommand(UserId, "token", CustomerId, StoreId, lines, "omit-one"),
            CancellationToken.None);

        Assert.True(result.IsSuccess, result.IsFailure ? result.Error.Code : null);
        Assert.Equal(100, result.Value.Added.Count);
        Assert.Equal([100], catalog.BatchSizes);
        Assert.Equal(1, catalog.SingleCalls);
    }

    [Fact]
    public async Task Checkout_facts_stay_scoped_to_the_request_customer()
    {
        Cart cart = CartWithLines(1);
        var catalog = new CapCatalog();
        var otherCustomer = Guid.Parse("20000000-0000-4000-8000-000000000099");
        Result<CheckoutContext> first = await CheckoutWorkflow.PrepareAsync(
            cart, cart.Items.ToArray(), new AudienceCustomers(), UserId, catalog, new OfferPricing(), "token", At, CancellationToken.None);
        Result<CheckoutContext> second = await CheckoutWorkflow.PrepareAsync(
            cart, cart.Items.ToArray(), new AudienceCustomers(), UserId, catalog, new OfferPricing(), "token", At, CancellationToken.None,
            pricingUserId: UserId);

        Assert.True(first.IsSuccess);
        Assert.True(second.IsSuccess);
        Assert.Equal([CustomerId, CustomerId], catalog.CustomerIds);
        Assert.DoesNotContain(otherCustomer, catalog.CustomerIds);
        Assert.Equal(first.Value.Facts[ProductId(0)].TaxPercent, second.Value.Facts[ProductId(0)].TaxPercent);
    }

    [Fact]
    public async Task Checkout_facts_follow_customer_and_store_without_sharing_results()
    {
        Cart cart = CartWithLines(1);
        var catalog = new CapCatalog();
        var otherCustomer = Guid.Parse("20000000-0000-4000-8000-000000000099");
        var otherStore = Guid.Parse("30000000-0000-4000-8000-000000000099");
        Result<CheckoutContext> first = await CheckoutWorkflow.PrepareAsync(
            cart, cart.Items.ToArray(), new AudienceCustomers(), UserId, catalog, new OfferPricing(), "token", At, CancellationToken.None);
        Cart other = Cart.Create(UserId, otherCustomer, otherStore, At).Value;
        other.AddItem(CartItem.Create(other.Id, ProductId(0), VendorProductId(0), VendorId, BranchId, PriceId, 1, 1000, "IRR", At, At, null).Value);
        Result<CheckoutContext> second = await CheckoutWorkflow.PrepareAsync(
            other, other.Items.ToArray(), new AudienceCustomers(), UserId, catalog, new OfferPricing(), "token", At, CancellationToken.None);

        Assert.True(first.IsSuccess);
        Assert.True(second.IsSuccess);
        Assert.Equal([CustomerId, otherCustomer], catalog.CustomerIds);
        Assert.Equal([StoreId, otherStore], catalog.StoreIds);
        Assert.Equal(0m, first.Value.Facts[ProductId(0)].TaxPercent);
        Assert.Equal(9m, second.Value.Facts[ProductId(0)].TaxPercent);
    }

    private static Cart CartWithLines(int count)
    {
        Cart cart = Cart.Create(UserId, CustomerId, StoreId, At).Value;
        for (int index = 0; index < count; index++)
        {
            cart.AddItem(CartItem.Create(
                cart.Id,
                ProductId(index),
                VendorProductId(index),
                VendorId,
                BranchId,
                PriceId,
                1,
                1000,
                "IRR",
                At,
                At,
                null).Value);
        }

        return cart;
    }

    private static Guid ProductId(int index) => Guid.Parse($"60000000-0000-4000-8000-{index + 1:D12}");

    private static Guid VendorProductId(int index) => Guid.Parse($"90000000-0000-4000-8000-{index + 1:D12}");

    private sealed class FixedClock : IDateTimeProvider
    {
        public DateTime UtcNow => At;
        public DateTime Now => At;
    }

    private sealed class MemoryUnitOfWork : IUnitOfWork
    {
        public Task SaveChangesAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
        public void ReleaseCommittedTracking() { }

        public Task<Result> SaveAsync(Error concurrencyError, Error conflictError, CancellationToken cancellationToken = default) =>
            Task.FromResult(Result.Success());

        public Task<Result<T>> ExecuteSerializableAsync<T>(
            Func<CancellationToken, Task<Result<T>>> action,
            Error concurrencyError,
            Error conflictError,
            CancellationToken cancellationToken = default) =>
            action(cancellationToken);

        public Task<Result> ExecuteSerializableAsync(
            Func<CancellationToken, Task<Result>> action,
            Error concurrencyError,
            Error conflictError,
            CancellationToken cancellationToken = default) =>
            action(cancellationToken);
    }

private sealed class MemoryCarts(Cart cart) : ICartCommandRepository
    {
        public Task<bool> ExistsAsync(System.Linq.Expressions.Expression<Func<Cart, bool>> predicate, CancellationToken cancellationToken = default) => Task.FromResult(predicate.Compile()(cart));
        public void Delete(Cart entity) => throw new NotSupportedException();
        public Task<Cart?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default) => Task.FromResult<Cart?>(cart);
        public Task<Cart?> GetOwnedAsync(Guid userId, Guid id, CancellationToken cancellationToken = default) =>
            Task.FromResult<Cart?>(userId == cart.UserId && id == cart.Id ? cart : null);
        public Task<Cart?> GetByOwnerScopeAsync(Guid userId, Guid customerId, Guid? storeId, CancellationToken cancellationToken = default) =>
            Task.FromResult<Cart?>(cart);
        public Task<IReadOnlyList<Cart>> ListOwnedAsync(Guid userId, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<Cart>>([cart]);
        public Task<CartItem?> GetItemAsync(Guid cartId, Guid itemId, CancellationToken cancellationToken = default) =>
            Task.FromResult(cart.Items.FirstOrDefault(item => item.Id == itemId));
        public Task<CartItem?> GetItemByOfferAsync(Guid cartId, Guid productId, Guid? vendorBranchId, CancellationToken cancellationToken = default) =>
            Task.FromResult(cart.Items.FirstOrDefault(item => item.ProductId == productId && item.VendorBranchId == vendorBranchId));
        public Task<CartItem?> GetItemByVendorProductAsync(Guid cartId, Guid vendorProductId, CancellationToken cancellationToken = default) =>
            Task.FromResult(cart.Items.FirstOrDefault(item => item.VendorProductId == vendorProductId));
        public Task<IReadOnlyList<CartItem>> ListItemsAsync(Guid cartId, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<CartItem>>([.. cart.Items]);
        public void Add(Cart cart) { }
        public void InsertItem(CartItem item) { }
        public void RemoveItem(CartItem item) { }
        public void RemoveItems(IEnumerable<CartItem> items) { }
        public Task<IReadOnlyList<OrderPro.Modules.Ordering.Domain.Carts.CartVolumeGiftChoices.CartVolumeGiftChoice>> ListVolumeGiftChoicesAsync(
            Guid cartId, Guid vendorBranchId, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<OrderPro.Modules.Ordering.Domain.Carts.CartVolumeGiftChoices.CartVolumeGiftChoice>>([]);
        public void UpsertVolumeGiftChoice(OrderPro.Modules.Ordering.Domain.Carts.CartVolumeGiftChoices.CartVolumeGiftChoice choice) { }
    }

    private sealed class MemoryOrders(Order order) : IOrderCommandRepository
    {
        public Task<bool> ExistsAsync(System.Linq.Expressions.Expression<Func<Order, bool>> predicate, CancellationToken cancellationToken = default) => Task.FromResult(predicate.Compile()(order));
        public Task<bool> OrderLineExistsAsync(Guid orderLineId, CancellationToken cancellationToken) => throw new NotSupportedException();
        public Task<bool> MatchesOrderPriceAsync(Guid orderLineId, Guid productId, long unitPriceMinorUnits, CancellationToken cancellationToken) => throw new NotSupportedException();
        public Task<Guid?> FindDiscountReservationAsync(Guid orderId, CancellationToken cancellationToken) => throw new NotSupportedException();
        public Task<Order?> GetOwnedAsync(Guid userId, Guid id, CancellationToken cancellationToken = default) =>
            Task.FromResult<Order?>(userId == UserId && id == order.Id ? order : null);
        public Task<Order?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<IReadOnlyList<Order>> ListOwnedAsync(Guid userId, Guid? customerId, Guid? storeId, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();
        public Task<bool> ExistsAsync(Guid id, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public void Add(Order order) => throw new NotSupportedException();
        public void InsertVolumeGiftDecision(OrderPro.Modules.Ordering.Domain.Orders.OrderVolumeGiftDecisions.OrderVolumeGiftDecision decision) =>
            throw new NotSupportedException();
        public void Delete(Order order) => throw new NotSupportedException();
    }

    private sealed class AudienceCustomers : ICustomerStoreAccessApi, ICustomerDirectoryApi, ICustomerCheckoutApi
    {
        public Task<Result<T>> WithActiveStoreAsync<T>(
            Guid customerId, Guid storeId, Func<CancellationToken, Task<Result<T>>> action,
            CancellationToken cancellationToken = default) =>
            action(cancellationToken);

        public Task<CustomerDiscountAudienceLookup> GetDiscountAudienceAsync(
            Guid userId, Guid customerId, Guid? storeId, bool delegated = false, CancellationToken cancellationToken = default) =>
            Task.FromResult(new CustomerDiscountAudienceLookup(
                true,
                new CustomerDiscountAudience(customerId, storeId, [], [], null, null, "", "", "", "", "", "", "", "", "", "")));

        public Task<IReadOnlyList<Guid>> GetStoreVendorBranchIdsAsync(Guid storeId, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<Guid>>([]);
        public Task<bool> IsVendorAssignedToStoreAsync(Guid storeId, Guid vendorId, CancellationToken cancellationToken = default) =>
            Task.FromResult(false);
        public Task<bool> IsStoreAccessibleAsync(Guid userId, Guid customerId, Guid storeId, CancellationToken cancellationToken = default) =>
            Task.FromResult(false);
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
    
        Task<Result<CustomerCheckoutSnapshot>> ICustomerCheckoutApi.GetCheckoutSnapshotAsync(Guid userId, Guid customerId, Guid storeId, CancellationToken cancellationToken) => throw new NotSupportedException();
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

    private sealed class CapCatalog : ICatalogQueryApi
    {
        public List<int> BatchSizes { get; } = [];
        public List<Guid> CustomerIds { get; } = [];
        public List<Guid> StoreIds { get; } = [];
        public int SingleCalls { get; private set; }
        public bool OmitLastFromSuccessfulBatch { get; init; }
        public int FailOnBatchNumber { get; init; }
        public CancellationTokenSource? CancelAfterFirstBatch { get; init; }

        public Task<Result<CatalogProductDiscountFacts>> GetProductDiscountFactsAsync(
            Guid productId, Guid customerId, Guid storeId, Guid userId, CancellationToken cancellationToken = default)
        {
            SingleCalls++;
            return Task.FromResult(Result.Success(Facts(productId, customerId)));
        }

        public async Task<Result<IReadOnlyList<CatalogProductDiscountFacts>>> GetProductDiscountFactsManyAsync(
            IReadOnlyList<Guid> productIds,
            Guid customerId,
            Guid storeId,
            Guid userId,
            CancellationToken cancellationToken = default)
        {
            Guid[] ids = [.. productIds.Where(id => id != Guid.Empty).Distinct()];
            BatchSizes.Add(ids.Length);
            CustomerIds.Add(customerId);
            StoreIds.Add(storeId);
            if (ids.Length is 0 or > CatalogProductDiscountFactsLimits.MaxProductIds)
            {
                return Result.Failure<IReadOnlyList<CatalogProductDiscountFacts>>(
                    Error.Problem("Products.InvalidProductIds", "invalid product id list"));
            }

            if (FailOnBatchNumber > 0 && BatchSizes.Count == FailOnBatchNumber)
            {
                return Result.Failure<IReadOnlyList<CatalogProductDiscountFacts>>(
                    Error.Problem("Catalog.FactsUnavailable", "catalog facts unavailable"));
            }

            if (CancelAfterFirstBatch is not null && BatchSizes.Count == 1)
            {
                await CancelAfterFirstBatch.CancelAsync();
            }

            IEnumerable<Guid> returned = OmitLastFromSuccessfulBatch && ids.Length > 0 ? ids[..^1] : ids;
            return Result.Success<IReadOnlyList<CatalogProductDiscountFacts>>([.. returned.Select(id => Facts(id, customerId))]);
        }

        public Task<IReadOnlyList<CatalogProductLookupItem>> LookupProductsAsync(IReadOnlyCollection<Guid> productIds, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<CatalogProductLookupItem>>([]);

        private static CatalogProductDiscountFacts Facts(Guid productId, Guid customerId) =>
            new(productId, "P", "SKU", "piece", 1, 0, 1, 1, customerId == CustomerId ? 0m : 9m, [], null, null, VendorId);
    }

    private sealed class OfferPricing : IPricingQueryApi
    {
        public Task<Result<IReadOnlyList<PricingVerifiedOffer>>> ResolveVerifiedOffersAsync(
            Guid customerId,
            Guid storeId,
            IReadOnlyList<PricingVerifiedOfferRequest> items,
            string accessToken,
            Guid userId = default,
            bool isVisitorSession = false,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(Result.Success<IReadOnlyList<PricingVerifiedOffer>>([.. items.Select(item => Quote(item.VendorProductId))]));

        public Task<Result<PricingVerifiedOffer>> ResolveVerifiedOfferAsync(
            Guid vendorProductId,
            int quantity,
            Guid customerId,
            Guid? storeId,
            string accessToken,
            Guid userId = default,
            bool isVisitorSession = false,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(Result.Success(Quote(vendorProductId)));

        public Task<Result<IReadOnlyList<PricingResolvedProductOffer>>> ResolveProductOffersAsync(
            Guid customerId,
            Guid storeId,
            IReadOnlyList<PricingProductOfferLine> lines,
            string accessToken,
            Guid userId = default,
            bool isVisitorSession = false,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(Result.Success<IReadOnlyList<PricingResolvedProductOffer>>(
                [.. lines.Select(line => new PricingResolvedProductOffer(line.ProductId, line.Quantity, QuoteForProduct(line.ProductId), null))]));

        public Task<IReadOnlyList<PricingVendorListPrice>> GetVendorListPricesAsync(IReadOnlyList<PricingVendorListPriceItem> items, Guid? vendorId = null, Guid? customerId = null, Guid? storeId = null, Guid userId = default, bool isVisitorSession = false, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();
        public Task<IReadOnlyList<PricingVendorListPrice>> GetVendorListPricesAsync(IReadOnlyList<PricingVendorListPriceItem> items, Guid? vendorId, Guid? customerId, Guid? storeId, IReadOnlyCollection<Guid> allowedVendorBranchIds, Guid userId = default, bool isVisitorSession = false, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();
        public Task<IReadOnlyList<Guid>> GetActiveProductIdsForBranchesAsync(IReadOnlyCollection<Guid> vendorBranchIds, IReadOnlyCollection<Guid> productIds, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();
        public Task<IReadOnlyList<Guid>> GetActiveProductIdsForVendorAsync(Guid vendorId, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();
        public Task<IReadOnlyList<PricingActiveBranchProduct>> GetActiveVendorOffersAsync(Guid vendorId, IReadOnlyCollection<Guid> productIds, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();
        public Task<PricingBranchProductIdsLookup> GetActiveProductIdsForBranchAsync(Guid vendorBranchId, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();
        public Task<IReadOnlyList<PricingActiveBranchProduct>> GetActiveBranchProductsAsync(IReadOnlyCollection<Guid> vendorBranchIds, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();
        public Task<IReadOnlyList<PricingActiveBranchProduct>> GetActiveBranchProductsAsync(IReadOnlyCollection<Guid> vendorBranchIds, IReadOnlyCollection<Guid> productIds, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();
        public Task<IReadOnlyList<VendorLookup>> GetVendorsAsync(CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();
        public Task<IReadOnlyList<PricingVendorBranchLookup>> LookupVendorBranchesAsync(
            IReadOnlyCollection<Guid> vendorBranchIds,
            CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<PricingVendorBranchLookup>>([]);

        private static PricingVerifiedOffer QuoteForProduct(Guid productId)
        {
            int index = int.Parse(productId.ToString("N")[^12..], System.Globalization.CultureInfo.InvariantCulture) - 1;
            return Quote(VendorProductId(index), productId);
        }

        private static PricingVerifiedOffer Quote(Guid vendorProductId, Guid? productId = null)
        {
            int index = int.Parse(vendorProductId.ToString("N")[^12..], System.Globalization.CultureInfo.InvariantCulture) - 1;
            return new PricingVerifiedOffer(
                vendorProductId,
                productId ?? ProductId(index),
                VendorId,
                BranchId,
                PriceId,
                1000m,
                0m,
                "vendor_price",
                "vendor-price:phase11",
                "CompanyA",
                "IRR",
                At,
                At,
                null,
                1,
                null,
                null);
        }
    }

    private sealed class OpenInventory : IInventoryAvailabilityApi
    {
        public Task<Result<decimal>> GetAvailableQuantityAsync(
            Guid productId, Guid storeId, Guid? vendorBranchId = null, CancellationToken cancellationToken = default) =>
            Task.FromResult(Result.Success(10_000m));

        public Task<IReadOnlyDictionary<Guid, bool>> GetPositiveStockMapAsync(
            Guid storeId, IReadOnlyList<InventoryBranchProductScope> branchProducts, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<InventoryAvailabilityLookup> LookupAvailableQuantitiesAsync(
            Guid storeId,
            IReadOnlyCollection<InventoryAvailabilityKey> keys,
            CancellationToken cancellationToken = default)
        {
            var quantities = keys.Distinct().ToDictionary(key => key, _ => 10_000m);
            return Task.FromResult(new InventoryAvailabilityLookup(quantities, new HashSet<InventoryAvailabilityKey>()));
        }
    }

    private sealed class SilentEngagement : IEngagementPricingApi, IEngagementReservationApi
    {
        public Task<EngagementCartPricingResult> PriceCartAsync(
            Guid? customerId,
            IReadOnlyList<Guid> customerCategoryIds,
            IReadOnlyList<Guid> storeCategoryIds,
            IReadOnlyList<string> couponCodes,
            IReadOnlyList<EngagementCartPriceLine> previewLines,
            IReadOnlyList<EngagementCartPriceLine> quoteLines,
            Guid? paymentMethodId = null,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(new EngagementCartPricingResult(true, [], new EngagementCartQuote(0, 0, 0, [])));

        public Task<EngagementCartPricingResult> PreviewCartPricesAsync(
            Guid? customerId,
            IReadOnlyList<Guid> customerCategoryIds,
            IReadOnlyList<Guid> storeCategoryIds,
            IReadOnlyList<EngagementCartPriceLine> lines,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(new EngagementCartPricingResult(true, [], null));

        public Task<EngagementCartPricingResult> QuoteCartAsync(
            Guid customerId,
            IReadOnlyList<Guid> customerCategoryIds,
            IReadOnlyList<Guid> storeCategoryIds,
            IReadOnlyList<string> couponCodes,
            IReadOnlyList<EngagementCartPriceLine> lines,
            Guid? paymentMethodId = null,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(new EngagementCartPricingResult(true, [], new EngagementCartQuote(0, 0, 0, [])));

        public Task<EngagementDiscountReservationResult> ReserveDiscountsAsync(
            Guid orderId,
            Guid customerId,
            IReadOnlyList<Guid> customerCategoryIds,
            IReadOnlyList<Guid> storeCategoryIds,
            Guid paymentMethodId,
            IReadOnlyList<string> couponCodes,
            IReadOnlyList<EngagementCartPriceLine> lines,
            CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<EngagementReservationCommitResult> CommitReservationAsync(
            Guid reservationId, Guid orderId, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<EngagementReservationCommitResult> ReleaseReservationAsync(
            Guid reservationId, Guid orderId, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();
        public Task<IReadOnlyList<EngagementStaleReservation>> ListStaleReservationsAsync(DateTime olderThanUtc, int limit, DateTime? afterExpiresAtUtc = null, Guid? afterReservationId = null, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();
        public Task<bool> IsReservationCommittedAsync(Guid reservationId, Guid orderId, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();
        public Task<EngagementReservationRecoveryStatus> GetReservationRecoveryStatusAsync(Guid reservationId, Guid orderId, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();
        public Task<IReadOnlyList<EngagementPricePreviewResult>> PreviewProductPricesAsync(IReadOnlyList<EngagementPricePreviewItem> items, Guid? customerId, IReadOnlyList<Guid> customerCategoryIds, IReadOnlyList<Guid> storeCategoryIds, Guid? vendorId = null, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();
    }
}
