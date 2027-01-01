using System.Reflection;
using Microsoft.Extensions.Logging.Abstractions;
using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Catalog.PublicApi;
using OrderPro.Modules.Customers.PublicApi;
using OrderPro.Modules.Engagement.PublicApi;
using OrderPro.Modules.Inventory.PublicApi;
using OrderPro.Modules.Ordering.Application.Abstractions.Data;
using OrderPro.Modules.Ordering.Application.Abstractions.Inventory;
using OrderPro.Modules.Ordering.Application.Carts.Commands.CheckoutCart;
using OrderPro.Modules.Ordering.Domain;
using OrderPro.Modules.Ordering.Domain.Carts;
using OrderPro.Modules.Ordering.Domain.Carts.CartItems;
using OrderPro.Modules.Ordering.Domain.Carts.CartVolumeGiftChoices;
using OrderPro.Modules.Ordering.Domain.DeliveryMethods;
using OrderPro.Modules.Ordering.Domain.Orders;
using OrderPro.Modules.Ordering.Domain.Orders.OrderVolumeGiftDecisions;
using OrderPro.Modules.Ordering.Domain.PaymentMethods;
using OrderPro.Modules.Ordering.Domain.VendorOrders;
using OrderPro.Modules.Pricing.PublicApi;

namespace OrderPro.Modules.Ordering.UnitTests.Carts;

public sealed class CheckoutUncertainResponseTests
{
    private static readonly DateTime At = new(2026, 12, 12, 0, 0, 0, DateTimeKind.Utc);
    private static readonly Guid UserId = Guid.Parse("10000000-0000-0000-0000-000000000001");
    private static readonly Guid CustomerId = Guid.Parse("10000000-0000-0000-0000-000000000002");
    private static readonly Guid StoreId = Guid.Parse("10000000-0000-0000-0000-000000000003");
    private static readonly Guid VendorId = Guid.Parse("10000000-0000-0000-0000-000000000004");
    private static readonly Guid VendorBranchId = Guid.Parse("10000000-0000-0000-0000-000000000005");
    private static readonly Guid ProductId = Guid.Parse("20000000-0000-0000-0000-000000000001");
    private static readonly Guid VendorProductId = Guid.Parse("20000000-0000-0000-0000-000000000002");
    private static readonly Guid PriceId = Guid.Parse("20000000-0000-0000-0000-000000000003");
    private static readonly byte[] RowVersionBytes = [1, 2, 3, 4];
    private const long UnitPrice = 1_000;
    private const string Key = "checkout-retry";

    [Fact]
    public async Task Uncommitted_discount_replay_is_pending_and_reserves_once()
    {
        var session = Session.Create(commitSucceeds: false);

        Result<CheckoutResponse> first = await session.Handle(session.Command());
        Result<CheckoutResponse> replay = await session.Handle(session.Command());

        AssertSucceeded(first);
        AssertSucceeded(replay);
        Assert.Equal(first.Value.OrderId, replay.Value.OrderId);
        Assert.True(first.Value.DiscountCommitPending);
        Assert.True(replay.Value.DiscountCommitPending);
        Assert.Equal(OrderingStatusDisplay.Checkout("PendingDiscountCommit"), replay.Value.Status);
        Assert.Equal(1, session.Engagement.ReserveCalls);
        Assert.Equal(1, session.Engagement.CommitCalls);
    }

    [Fact]
    public async Task Committed_discount_replay_is_submitted_without_a_second_reserve()
    {
        var session = Session.Create(commitSucceeds: true);

        Result<CheckoutResponse> first = await session.Handle(session.Command());
        Result<CheckoutResponse> replay = await session.Handle(session.Command());

        AssertSucceeded(first);
        AssertSucceeded(replay);
        Assert.Equal(first.Value.OrderId, replay.Value.OrderId);
        Assert.False(first.Value.DiscountCommitPending);
        Assert.Equal(OrderingStatusDisplay.Checkout("PendingReservation"), first.Value.Status);
        Assert.False(replay.Value.DiscountCommitPending);
        Assert.Equal(OrderingStatusDisplay.Checkout("Submitted"), replay.Value.Status);
        Assert.Equal(1, session.Engagement.ReserveCalls);
        Assert.Equal(1, session.Engagement.CommitCalls);
    }

    [Fact]
    public async Task Commit_check_throw_is_pending_without_a_second_reserve()
    {
        var session = Session.Create(commitSucceeds: true);
        session.Engagement.ThrowOnCommitCheck = true;

        Result<CheckoutResponse> first = await session.Handle(session.Command());
        Result<CheckoutResponse> replay = await session.Handle(session.Command());

        AssertSucceeded(first);
        AssertSucceeded(replay);
        Assert.Equal(first.Value.OrderId, replay.Value.OrderId);
        Assert.True(replay.Value.DiscountCommitPending);
        Assert.Equal(OrderingStatusDisplay.Checkout("PendingDiscountCommit"), replay.Value.Status);
        Assert.Equal(1, session.Engagement.ReserveCalls);
        Assert.Equal(1, session.Engagement.CommitCalls);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Different_payment_or_notes_on_the_same_key_is_an_idempotency_conflict(bool changePayment)
    {
        var session = Session.Create(commitSucceeds: true);
        Result<CheckoutResponse> first = await session.Handle(session.Command(notes: "leave at door"));
        CheckoutCartCommand changed = changePayment
            ? session.Command(notes: "leave at door", paymentMethodId: Guid.NewGuid())
            : session.Command(notes: "different note");

        Result<CheckoutResponse> replay = await session.Handle(changed);

        AssertSucceeded(first);
        Assert.True(replay.IsFailure);
        Assert.Equal(OrderingErrors.IdempotencyConflict.Code, replay.Error.Code);
        Assert.Equal(1, session.Engagement.ReserveCalls);
    }

    [Fact]
    public async Task Different_cart_row_version_after_claim_still_replays()
    {
        var session = Session.Create(commitSucceeds: true);
        string staleVersion = Convert.ToBase64String([9, 9, 9, 9]);

        Result<CheckoutResponse> first = await session.Handle(session.Command());
        Result<CheckoutResponse> replay = await session.Handle(session.Command(rowVersion: staleVersion));

        AssertSucceeded(first);
        AssertSucceeded(replay);
        Assert.NotEqual(session.RowVersion, staleVersion);
        Assert.Equal(first.Value.OrderId, replay.Value.OrderId);
        Assert.False(replay.Value.DiscountCommitPending);
        Assert.Equal(OrderingStatusDisplay.Checkout("Submitted"), replay.Value.Status);
        Assert.Equal(1, session.Engagement.ReserveCalls);
    }

    [Fact]
    public async Task Trimmed_notes_on_the_same_key_still_replay()
    {
        var session = Session.Create(commitSucceeds: true);

        Result<CheckoutResponse> first = await session.Handle(session.Command(notes: null));
        Result<CheckoutResponse> replay = await session.Handle(session.Command(notes: "   "));

        AssertSucceeded(first);
        AssertSucceeded(replay);
        Assert.Equal(first.Value.OrderId, replay.Value.OrderId);
        Assert.Equal(OrderingStatusDisplay.Checkout("Submitted"), replay.Value.Status);
        Assert.Equal(1, session.Engagement.ReserveCalls);
    }

    [Fact]
    public async Task Store_inactive_at_commit_blocks_checkout_after_successful_preflight()
    {
        var session = Session.Create(commitSucceeds: true, storeActiveAtCommit: false);

        Result<CheckoutResponse> result = await session.Handle(session.Command());

        Assert.True(result.IsFailure);
        Assert.Equal("Stores.Inactive", result.Error.Code);
        Assert.Equal(1, session.Engagement.ReserveCalls);
        Assert.Equal(0, session.Engagement.CommitCalls);
    }

    [Fact]
    public async Task Store_status_unavailable_blocks_checkout_without_creating_an_order()
    {
        var session = Session.Create(commitSucceeds: true, storeStatusAvailable: false);

        Result<CheckoutResponse> result = await session.Handle(session.Command());

        Assert.True(result.IsFailure);
        Assert.Equal("Stores.CheckoutUnavailable", result.Error.Code);
        Assert.Equal(0, session.Engagement.CommitCalls);
    }

    private static void AssertSucceeded(Result<CheckoutResponse> result) =>
        Assert.True(result.IsSuccess, result.IsSuccess ? string.Empty : result.Error.Code);

    private sealed class Session
    {
        private Session(
            TrackingEngagement engagement,
            CheckoutCartCommandHandler handler,
            Guid cartId,
            Guid paymentMethodId,
            Guid deliveryMethodId,
            string rowVersion)
        {
            Engagement = engagement;
            Handler = handler;
            CartId = cartId;
            PaymentMethodId = paymentMethodId;
            DeliveryMethodId = deliveryMethodId;
            RowVersion = rowVersion;
        }

        public TrackingEngagement Engagement { get; }
        public CheckoutCartCommandHandler Handler { get; }
        public Guid CartId { get; }
        public Guid PaymentMethodId { get; }
        public Guid DeliveryMethodId { get; }
        public string RowVersion { get; }

        public static Session Create(
            bool commitSucceeds,
            bool storeActiveAtCommit = true,
            bool storeStatusAvailable = true)
        {
            Cart cart = Cart.Create(UserId, CustomerId, StoreId, At).Value;
            CartItem item = CartItem.Create(
                cart.Id,
                ProductId,
                VendorProductId,
                VendorId,
                VendorBranchId,
                PriceId,
                1,
                UnitPrice,
                "IRR",
                At,
                At,
                null).Value;
            cart.AddItem(item);
            string rowVersion = Convert.ToBase64String(RowVersionBytes);
            typeof(Cart).GetProperty(nameof(Cart.RowVersion))!.SetValue(cart, RowVersionBytes);

            PaymentMethod payment = PaymentMethod.Create("cash", "Cash", "", 0, true, true, false, false, At).Value;
            DeliveryMethod delivery = DeliveryMethod.Create("courier", "Courier", "", 0, true, true, At).Value;
            var engagement = new TrackingEngagement { CommitSucceeds = commitSucceeds };
            var handler = new CheckoutCartCommandHandler(
                new MemoryCarts(cart),
                new MemoryOrders(),
                new MemoryVendorOrders(),
                OrderingIdempotencyFixture.Create(),
                new MemoryPayments(payment),
                new MemoryDeliveries(delivery),
                new MemoryCustomers(storeActiveAtCommit, storeStatusAvailable),
                new MemoryCustomers(storeActiveAtCommit, storeStatusAvailable),
                new MemoryCatalog(),
                new MemoryPricing(),
                new MemoryInventory(),
                engagement,
                new ImmediateUnitOfWork(),
                new FixedClock(),
                NullLogger<CheckoutCartCommandHandler>.Instance,
                new DisabledStockReservationCoordinator());

            return new Session(engagement, handler, cart.Id, payment.Id, delivery.Id, rowVersion);
        }

        public CheckoutCartCommand Command(
            string? notes = "leave at door",
            string? rowVersion = null,
            Guid? paymentMethodId = null) =>
            new(
                UserId,
                UserId,
                null,
                "token",
                CartId,
                paymentMethodId ?? PaymentMethodId,
                DeliveryMethodId,
                VendorId,
                VendorBranchId,
                notes,
                rowVersion ?? RowVersion,
                Key);

        public Task<Result<CheckoutResponse>> Handle(CheckoutCartCommand command) =>
            Handler.Handle(command, CancellationToken.None);
    }

    private sealed class TrackingEngagement : IEngagementPricingApi, IEngagementReservationApi
    {
        private static readonly Guid ReservationId = Guid.Parse("30000000-0000-0000-0000-000000000001");

        public bool CommitSucceeds { get; set; }
        public bool ThrowOnCommitCheck { get; set; }
        public bool Committed { get; private set; }
        public int ReserveCalls { get; private set; }
        public int CommitCalls { get; private set; }

        public Task<EngagementDiscountReservationResult> ReserveDiscountsAsync(
            Guid orderId,
            Guid customerId,
            IReadOnlyList<Guid> customerCategoryIds,
            IReadOnlyList<Guid> storeCategoryIds,
            Guid paymentMethodId,
            IReadOnlyList<string> couponCodes,
            IReadOnlyList<EngagementCartPriceLine> lines,
            CancellationToken cancellationToken = default)
        {
            ReserveCalls++;
            return Task.FromResult(new EngagementDiscountReservationResult(
                true,
                null,
                ReservationId,
                orderId,
                "Reserved",
                At.AddMinutes(30),
                false,
                new EngagementCartQuote(UnitPrice, 0, UnitPrice, [])));
        }

        public Task<EngagementReservationCommitResult> CommitReservationAsync(
            Guid reservationId,
            Guid orderId,
            CancellationToken cancellationToken = default)
        {
            CommitCalls++;
            if (!CommitSucceeds)
            {
                return Task.FromResult(new EngagementReservationCommitResult(false, false, "Transient"));
            }

            Committed = true;
            return Task.FromResult(new EngagementReservationCommitResult(true, false, null));
        }

        public Task<bool> IsReservationCommittedAsync(
            Guid reservationId,
            Guid orderId,
            CancellationToken cancellationToken = default)
        {
            if (ThrowOnCommitCheck)
            {
                throw new InvalidOperationException("commit check failed");
            }

            return Task.FromResult(Committed);
        }

        public Task<EngagementReservationRecoveryStatus> GetReservationRecoveryStatusAsync(
            Guid reservationId, Guid orderId, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<EngagementReservationCommitResult> ReleaseReservationAsync(
            Guid reservationId, Guid orderId, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<IReadOnlyList<EngagementStaleReservation>> ListStaleReservationsAsync(
            DateTime olderThanUtc, int limit, DateTime? afterExpiresAtUtc = null, Guid? afterReservationId = null,
            CancellationToken cancellationToken = default) =>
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
    }

    private sealed class FixedClock : IDateTimeProvider
    {
        public DateTime UtcNow => At;
        public DateTime Now => At;
    }

    private sealed class ImmediateUnitOfWork : IUnitOfWork
    {
        public void ReleaseCommittedTracking() { }

        public Task SaveChangesAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;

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


    private sealed class MemoryOrders : IOrderCommandRepository
    {
        private readonly Dictionary<Guid, Order> orders = [];

        public Task<Order?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
            Task.FromResult(orders.GetValueOrDefault(id));

        public Task<Order?> GetOwnedAsync(Guid userId, Guid id, CancellationToken cancellationToken = default) =>
            GetByIdAsync(id, cancellationToken);

        public Task<IReadOnlyList<Order>> ListOwnedAsync(
            Guid userId, Guid? customerId, Guid? storeId, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<Order>>(orders.Values.ToArray());

        public Task<bool> ExistsAsync(Guid id, CancellationToken cancellationToken = default) =>
            Task.FromResult(orders.ContainsKey(id));

        public void Add(Order order) => orders[order.Id] = order;

        public void InsertVolumeGiftDecision(OrderVolumeGiftDecision decision)
        {
        }

        public void Delete(Order order) => orders.Remove(order.Id);
        public Task<bool> ExistsAsync(System.Linq.Expressions.Expression<Func<Order, bool>> predicate, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<bool> OrderLineExistsAsync(Guid orderLineId, CancellationToken cancellationToken) => throw new NotSupportedException();
        public Task<bool> MatchesOrderPriceAsync(Guid orderLineId, Guid productId, long unitPriceMinorUnits, CancellationToken cancellationToken) => throw new NotSupportedException();
        public Task<Guid?> FindDiscountReservationAsync(Guid orderId, CancellationToken cancellationToken) => throw new NotSupportedException();
    }

    private sealed class MemoryVendorOrders : IVendorOrderCommandRepository
    {
        public Task<VendorOrder?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
            Task.FromResult<VendorOrder?>(null);

        public Task<IReadOnlyList<VendorOrder>> ListAsync(
            Guid? orderId, Guid? vendorBranchId, VendorOrderStatus? status, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<VendorOrder>>([]);

        public void Add(VendorOrder vendorOrder)
        {
        }
        public Task<bool> ExistsAsync(System.Linq.Expressions.Expression<Func<VendorOrder, bool>> predicate, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public void Delete(VendorOrder entity) => throw new NotSupportedException();
    }

    private sealed class MemoryPayments(PaymentMethod method) : IPaymentMethodCommandRepository
    {
        public Task<PaymentMethod?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
            Task.FromResult<PaymentMethod?>(method.Id == id ? method : null);

        public Task<PaymentMethod?> GetByCodeAsync(string code, CancellationToken cancellationToken = default) =>
            Task.FromResult<PaymentMethod?>(null);

        public Task<IReadOnlyList<PaymentMethod>> ListAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<PaymentMethod>>([method]);

        public void Add(PaymentMethod method)
        {
        }
        public Task<bool> ExistsAsync(System.Linq.Expressions.Expression<Func<PaymentMethod, bool>> predicate, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public void Delete(PaymentMethod entity) => throw new NotSupportedException();
    }

    private sealed class MemoryDeliveries(DeliveryMethod method) : IDeliveryMethodCommandRepository
    {
        public Task<DeliveryMethod?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
            Task.FromResult<DeliveryMethod?>(method.Id == id ? method : null);

        public Task<DeliveryMethod?> GetByCodeAsync(string code, CancellationToken cancellationToken = default) =>
            Task.FromResult<DeliveryMethod?>(null);

        public Task<IReadOnlyList<DeliveryMethod>> ListAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<DeliveryMethod>>([method]);

        public void Add(DeliveryMethod method)
        {
        }
        public Task<bool> ExistsAsync(System.Linq.Expressions.Expression<Func<DeliveryMethod, bool>> predicate, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public void Delete(DeliveryMethod entity) => throw new NotSupportedException();
    }

    private sealed class MemoryCarts(Cart cart) : ICartCommandRepository
    {
        public Task<Cart?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
            Task.FromResult<Cart?>(cart.Id == id ? cart : null);

        public Task<Cart?> GetOwnedAsync(Guid userId, Guid id, CancellationToken cancellationToken = default) =>
            Task.FromResult<Cart?>(userId == cart.UserId && id == cart.Id ? cart : null);

        public Task<Cart?> GetByOwnerScopeAsync(
            Guid userId, Guid customerId, Guid? storeId, CancellationToken cancellationToken = default) =>
            Task.FromResult<Cart?>(cart);

        public Task<IReadOnlyList<Cart>> ListOwnedAsync(Guid userId, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<Cart>>([cart]);

        public Task<CartItem?> GetItemAsync(Guid cartId, Guid itemId, CancellationToken cancellationToken = default) =>
            Task.FromResult(cart.Items.FirstOrDefault(item => item.Id == itemId));

        public Task<CartItem?> GetItemByOfferAsync(
            Guid cartId, Guid productId, Guid? vendorBranchId, CancellationToken cancellationToken = default) =>
            Task.FromResult(cart.Items.FirstOrDefault(item => item.ProductId == productId));

        public Task<CartItem?> GetItemByVendorProductAsync(
            Guid cartId, Guid vendorProductId, CancellationToken cancellationToken = default) =>
            Task.FromResult(cart.Items.FirstOrDefault(item => item.VendorProductId == vendorProductId));

        public Task<IReadOnlyList<CartItem>> ListItemsAsync(Guid cartId, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<CartItem>>(cart.Items.ToArray());

        public void Add(Cart cart)
        {
        }

        public void InsertItem(CartItem item) => cart.AddItem(item);

        public void RemoveItem(CartItem item) => cart.RemoveItem(item);

        public void RemoveItems(IEnumerable<CartItem> items)
        {
            foreach (CartItem item in items.ToArray())
            {
                cart.RemoveItem(item);
            }
        }

        public Task<IReadOnlyList<CartVolumeGiftChoice>> ListVolumeGiftChoicesAsync(
            Guid cartId, Guid vendorBranchId, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<CartVolumeGiftChoice>>([]);

        public void UpsertVolumeGiftChoice(CartVolumeGiftChoice choice)
        {
        }
        public Task<bool> ExistsAsync(System.Linq.Expressions.Expression<Func<Cart, bool>> predicate, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public void Delete(Cart entity) => throw new NotSupportedException();
    }

    internal sealed class MemoryCustomers(bool active = true, bool statusAvailable = true) : ICustomerStoreAccessApi, ICustomerCheckoutApi
    {
        Task<bool> ICustomerStoreAccessApi.CanAccessStoreOrderHistoryAsync(
            Guid userId, Guid customerId, Guid storeId, CancellationToken cancellationToken) =>
            Task.FromResult(false);

        Task<Result<IReadOnlyList<Guid>>> ICustomerStoreAccessApi.GetOrderableVendorBranchIdsAsync(
            Guid userId,
            Guid customerId,
            Guid storeId,
            bool delegated,
            CancellationToken cancellationToken) =>
            Task.FromResult(Result.Failure<IReadOnlyList<Guid>>(
                Error.Problem("Customers.OrderableBranchesUnavailable", "Orderable branches are not available.")));

        Task<Result<IReadOnlyList<CustomerOrderableBranch>>> ICustomerStoreAccessApi.GetOrderableBranchesAsync(
            Guid userId,
            Guid customerId,
            Guid storeId,
            bool delegated,
            CancellationToken cancellationToken) =>
            Task.FromResult(Result.Failure<IReadOnlyList<CustomerOrderableBranch>>(
                Error.Problem("Customers.OrderableBranchesUnavailable", "Orderable branches are not available.")));

        Task<Result> ICustomerStoreAccessApi.EnsurePricingScopeAsync(
            Guid? customerId,
            Guid? storeId,
            Guid userId,
            CancellationToken cancellationToken) =>
            Task.FromResult(Result.Failure(
                Error.Problem("Customers.PricingScopeUnavailable", "Pricing scope is not available.")));

        Task<VendorBranchAccessRequestStatus?> ICustomerStoreAccessApi.GetLatestVendorBranchAccessRequestStatusAsync(
            Guid storeId,
            Guid customerId,
            Guid vendorId,
            CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        Task<bool> ICustomerStoreAccessApi.CanAccessFinancialScopeAsync(
            Guid userId,
            Guid customerId,
            CancellationToken cancellationToken) =>
            Task.FromResult(false);

        Task<Result<bool>> ICustomerStoreAccessApi.CheckStoreAccessAsync(
            Guid userId, Guid customerId, Guid storeId, CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        Task<Result<bool>> ICustomerStoreAccessApi.ValidateActiveResourceScopeAsync(
            Guid customerId, Guid? storeId, CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        Task<Result<CustomerStorefrontAudience>> ICustomerStoreAccessApi.GetStorefrontAudienceForUserAsync(
            Guid userId, Guid customerId, Guid storeId, CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        Task<Result<CustomerDiscountCategories>> ICustomerStoreAccessApi.GetDiscountCategoriesAsync(
            Guid userId, Guid customerId, Guid? storeId, CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        Task<Result<VendorBranchAccessRequestStatus?>> ICustomerStoreAccessApi.LookupVendorBranchAccessRequestStatusAsync(
            Guid storeId, Guid customerId, Guid vendorId, CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        Task<Result<CustomerCheckoutSnapshot>> ICustomerCheckoutApi.GetCheckoutSnapshotAsync(
            Guid userId, Guid customerId, Guid storeId, CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public Task<Result<T>> WithActiveStoreAsync<T>(
            Guid customerId, Guid storeId, Func<CancellationToken, Task<Result<T>>> action,
            CancellationToken cancellationToken = default)
        {
            if (!statusAvailable)
            {
                return Task.FromResult(Result.Failure<T>(
                    Error.Conflict("Stores.CheckoutUnavailable", "Store status is unavailable.")));
            }

            return active
                ? action(cancellationToken)
                : Task.FromResult(Result.Failure<T>(Error.Conflict("Stores.Inactive", "The store is inactive.")));
        }

        public Task<CustomerDiscountAudienceLookup> GetDiscountAudienceAsync(
            Guid userId, Guid customerId, Guid? storeId, bool delegated = false, CancellationToken cancellationToken = default) =>
            Task.FromResult(new CustomerDiscountAudienceLookup(
                true,
                new CustomerDiscountAudience(
                    customerId, storeId, [], [], null, null,
                    string.Empty, string.Empty, string.Empty, string.Empty, string.Empty,
                    string.Empty, string.Empty, string.Empty, string.Empty, string.Empty)));

        public Task<bool> IsStoreAccessibleAsync(
            Guid userId, Guid customerId, Guid storeId, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<CustomerStorefrontAudienceLookup> GetStorefrontAudienceAsync(
            Guid userId, Guid customerId, Guid storeId, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();
    }

    private sealed class MemoryCatalog : ICatalogQueryApi, ICatalogImportApi
    {
        public Task<Result<CatalogProductDiscountFacts>> GetProductDiscountFactsAsync(
            Guid productId, Guid customerId, Guid storeId, Guid userId, CancellationToken cancellationToken = default) =>
            Task.FromResult(Result.Success(Facts(productId)));

        public Task<Result<IReadOnlyList<CatalogProductDiscountFacts>>> GetProductDiscountFactsManyAsync(
            IReadOnlyList<Guid> productIds, Guid customerId, Guid storeId, Guid userId,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(Result.Success<IReadOnlyList<CatalogProductDiscountFacts>>(
                [.. productIds.Distinct().Select(Facts)]));





        public Task<IReadOnlyList<CatalogProductLookupItem>> LookupProductsAsync(
            IReadOnlyCollection<Guid> productIds, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        private static CatalogProductDiscountFacts Facts(Guid productId) =>
            new(productId, "Product", "SKU", "piece", 1, 0, 1, 1, 0m, [], null, null);
    
        public Task<ImportCatalogBrandsResponse> ImportBrandsAsync(
            ImportCatalogBrandsRequest request, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();
        public Task<ImportCatalogCategoriesResponse> ImportCategoriesAsync(
            ImportCatalogCategoriesRequest request, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();
        public Task<ImportCatalogProductCategoriesResponse> ImportProductCategoriesAsync(
            ImportCatalogProductCategoriesRequest request, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();
        public Task<ImportCatalogProductsResponse> ImportProductsAsync(
            ImportCatalogProductsRequest request, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();
    }

    private sealed class MemoryPricing : IPricingQueryApi, IPricingImportApi
    {
        public Task<Result<IReadOnlyList<PricingVerifiedOffer>>> ResolveVerifiedOffersAsync(
            Guid customerId,
            Guid storeId,
            IReadOnlyList<PricingVerifiedOfferRequest> items,
            string accessToken,
            Guid userId = default,
            bool isVisitorSession = false,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(Result.Success<IReadOnlyList<PricingVerifiedOffer>>([Offer()]));

        public Task<IReadOnlyList<PricingVendorBranchLookup>> LookupVendorBranchesAsync(
            IReadOnlyCollection<Guid> vendorBranchIds, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<PricingVendorBranchLookup>>(
            [
                new(VendorBranchId, "Branch", "branch", VendorId, "Vendor", true)
            ]);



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

        private static PricingVerifiedOffer Offer() =>
            new(
                VendorProductId,
                ProductId,
                VendorId,
                VendorBranchId,
                PriceId,
                UnitPrice,
                0m,
                "vendor_price",
                "vendor-price:test",
                "Vendor",
                "IRR",
                At,
                At,
                null,
                1,
                null,
                null);
    
        public Task<ImportPricingVendorPricesResponse> ImportVendorPricesAsync(
            ImportPricingVendorPricesRequest request, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();
        public Task<ImportPricingVendorProductsResponse> ImportVendorProductsAsync(
            ImportPricingVendorProductsRequest request, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();
    }

    private sealed class DisabledStockReservationCoordinator : IOrderStockReservationCoordinator
    {
        public bool IsDistributorAtomicReservationEnabled => false;

        public Task<Result> ReserveAsync(Order order, IReadOnlyList<OrderPro.Modules.Ordering.Domain.VendorOrders.VendorOrder> vendorOrders, CancellationToken cancellationToken) =>
            Task.FromResult(Result.Success());

        public Task<Result> CancelBeforeDispatchAsync(
            Guid orderId, Guid? vendorOrderId, string reasonCode, string idempotencyKey, CancellationToken cancellationToken) =>
            Task.FromResult(Result.Success());

        public Task<Result> MarkReadyToSendAsync(Guid orderId, CancellationToken cancellationToken) =>
            Task.FromResult(Result.Success());

        public Task<bool> HasDistributorReservationAsync(Guid orderId, CancellationToken cancellationToken) =>
            Task.FromResult(false);
    }

    private sealed class MemoryInventory : IInventoryAvailabilityApi
    {
        public Task<IReadOnlyDictionary<Guid, bool>> GetPositiveStockMapAsync(
            Guid storeId, IReadOnlyList<InventoryBranchProductScope> branchProducts,
            CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();
    }
}
