using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Ordering.Application.Abstractions.Catalog;
using OrderPro.Modules.Ordering.Application.Abstractions.Data;
using OrderPro.Modules.Ordering.Application.Abstractions.Inventory;
using OrderPro.Modules.Ordering.Application.Abstractions.Pricing;
using OrderPro.Modules.Ordering.Application.Orders.Commands.ReorderOrder;
using OrderPro.Modules.Ordering.Application.Carts.Commands.AddProductsToCart;
using OrderPro.Modules.Ordering.Domain.Carts;
using OrderPro.Modules.Ordering.Domain.Carts.CartItems;
using OrderPro.Modules.Ordering.Domain.Orders;
using OrderPro.Modules.Ordering.Domain.RoutingOperations;

namespace OrderPro.Modules.Ordering.UnitTests;

public sealed class ReorderPreparationTests
{
    private static readonly Guid UserId = Guid.NewGuid();
    private static readonly Guid CustomerId = Guid.NewGuid();
    private static readonly Guid StoreId = Guid.NewGuid();
    private static readonly Guid ProductId = Guid.NewGuid();
    private static readonly Guid OfferId = Guid.NewGuid();
    private static readonly Guid VendorId = Guid.NewGuid();
    private static readonly Guid BranchId = Guid.NewGuid();
    private static readonly Guid PriceId = Guid.NewGuid();
    private static readonly DateTime At = new(2026, 11, 30, 0, 0, 0, DateTimeKind.Utc);

    [Fact]
    public async Task Reorder_prepares_external_facts_before_transaction_and_replay_does_not_increment()
    {
        (Order order, Cart cart) = CreateScenario();
        var work = new FakeUnitOfWork();
        var pricing = new FakePricing(work);
        var facts = new FakeCatalog(work);
        var inventory = new FakeInventory(work);
        var handler = new ReorderOrderCommandHandler(new FakeOrders(order), new FakeCarts(cart),
            new FakeOperations(), pricing, facts, inventory, work, new FixedClock());
        ReorderOrderCommand command = new(UserId, "token", order.Id, StoreId, "reorder-key");

        Result<ReorderResultResponse> first = await handler.Handle(command, CancellationToken.None);
        Result<ReorderResultResponse> replay = await handler.Handle(command, CancellationToken.None);

        Assert.True(first.IsSuccess);
        Assert.True(replay.IsSuccess);
        Assert.True(replay.Value.Replayed);
        Assert.Equal(2, Assert.Single(cart.Items).Quantity);
        Assert.Equal(1, pricing.BatchCalls);
        Assert.Equal(1, facts.BatchCalls);
        Assert.Equal(1, inventory.BatchCalls);
        Assert.Equal(1, work.TransactionCalls);
        Assert.False(pricing.CallInsideTransaction);
        Assert.False(facts.CallInsideTransaction);
        Assert.False(inventory.CallInsideTransaction);
    }

    [Fact]
    public async Task Concurrent_quantity_change_causes_conflict_without_applying_prepared_quote()
    {
        (Order order, Cart cart) = CreateScenario();
        var work = new FakeUnitOfWork(() =>
        {
            CartItem item = Assert.Single(cart.Items);
            Assert.True(item.ReplaceQuote(3, PriceId, 1000, "IRR", At, At, null).IsSuccess);
        });
        var handler = new ReorderOrderCommandHandler(new FakeOrders(order), new FakeCarts(cart),
            new FakeOperations(), new FakePricing(work), new FakeCatalog(work), new FakeInventory(work), work,
            new FixedClock());

        Result<ReorderResultResponse> result = await handler.Handle(
            new ReorderOrderCommand(UserId, "token", order.Id, StoreId, "concurrent"),
            CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal(CartErrors.ConcurrencyConflict.Code, result.Error.Code);
        Assert.Equal(3, Assert.Single(cart.Items).Quantity);
    }

    [Fact]
    public async Task Changed_branch_is_skipped_without_replacing_the_cart_offer()
    {
        (Order order, Cart cart) = CreateScenario();
        var work = new FakeUnitOfWork();
        var handler = new ReorderOrderCommandHandler(new FakeOrders(order), new FakeCarts(cart),
            new FakeOperations(), new FakePricing(work, Guid.NewGuid()), new FakeCatalog(work),
            new FakeInventory(work), work, new FixedClock());

        Result<ReorderResultResponse> result = await handler.Handle(
            new ReorderOrderCommand(UserId, "token", order.Id, StoreId, "changed-branch"),
            CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Empty(result.Value.Added);
        Assert.Single(result.Value.Skipped);
        Assert.Equal(1, Assert.Single(cart.Items).Quantity);
    }

    [Fact]
    public async Task Insufficient_branch_stock_is_skipped()
    {
        (Order order, Cart cart) = CreateScenario();
        var work = new FakeUnitOfWork();
        var handler = new ReorderOrderCommandHandler(new FakeOrders(order), new FakeCarts(cart),
            new FakeOperations(), new FakePricing(work), new FakeCatalog(work),
            new FakeInventory(work, 1m), work, new FixedClock());

        Result<ReorderResultResponse> result = await handler.Handle(
            new ReorderOrderCommand(UserId, "token", order.Id, StoreId, "no-stock"),
            CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Empty(result.Value.Added);
        Assert.Single(result.Value.Skipped);
        Assert.Equal(1, Assert.Single(cart.Items).Quantity);
    }

    private static (Order Order, Cart Cart) CreateScenario()
    {
        Order order = Order.Create(UserId, CustomerId, At, StoreId).Value;
        Assert.True(order.AddLine(ProductId, OfferId, PriceId, 1, 1000, "IRR",
            At, At, null, BranchId).IsSuccess);
        Cart cart = Cart.Create(UserId, CustomerId, StoreId, At).Value;
        cart.AddItem(CartItem.Create(cart.Id, ProductId, OfferId, VendorId, BranchId, PriceId,
            1, 1000, "IRR", At, At, null).Value);
        return (order, cart);
    }

    private sealed class FixedClock : IDateTimeProvider
    {
        public DateTime UtcNow => At;
        public DateTime Now => At;
    }

    private sealed class FakeUnitOfWork(Action? before = null) : IUnitOfWork
    {
        public int TransactionCalls { get; private set; }
        public bool InTransaction { get; private set; }

        public async Task<Result<T>> ExecuteSerializableAsync<T>(Func<CancellationToken, Task<Result<T>>> action,
            Error concurrencyError, Error conflictError, CancellationToken cancellationToken = default)
        {
            TransactionCalls++;
            before?.Invoke();
            InTransaction = true;
            try { return await action(cancellationToken); }
            finally { InTransaction = false; }
        }

        public Task<Result> ExecuteSerializableAsync(Func<CancellationToken, Task<Result>> action,
            Error concurrencyError, Error conflictError, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<int> SaveChangesAsync(CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<Result> SaveAsync(Error concurrencyError, Error conflictError,
            CancellationToken cancellationToken = default) => throw new NotSupportedException();
    }

    private sealed class FakeOrders(Order order) : IOrderRepository
    {
        public Task<Order?> GetOwnedAsync(Guid userId, Guid id, CancellationToken cancellationToken = default) =>
            Task.FromResult<Order?>(userId == UserId && id == order.Id ? order : null);
        public Task<Order?> GetAsync(Guid id, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();
        public Task<IReadOnlyList<Order>> ListOwnedAsync(Guid userId, Guid? customerId, Guid? storeId,
            CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<bool> ExistsAsync(Guid id, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();
        public void Insert(Order order) => throw new NotSupportedException();
        public void Delete(Order order) => throw new NotSupportedException();
    }

    private sealed class FakeCarts(Cart cart) : ICartRepository
    {
        public Task<Cart?> GetByOwnerScopeAsync(Guid userId, Guid customerId, Guid? storeId,
            CancellationToken cancellationToken = default) =>
            Task.FromResult<Cart?>(userId == UserId && customerId == CustomerId && storeId == StoreId
                ? cart : null);
        public Task<IReadOnlyList<CartItem>> ListItemsAsync(Guid cartId,
            CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<CartItem>>(cart.Items.ToArray());
        public void InsertItem(CartItem item) => throw new NotSupportedException();
        public Task<Cart?> GetAsync(Guid id, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();
        public Task<Cart?> GetOwnedAsync(Guid userId, Guid id, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();
        public Task<IReadOnlyList<Cart>> ListOwnedAsync(Guid userId,
            CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<CartItem?> GetItemAsync(Guid cartId, Guid itemId,
            CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<CartItem?> GetItemByOfferAsync(Guid cartId, Guid productId, Guid? vendorBranchId,
            CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<CartItem?> GetItemByVendorProductAsync(Guid cartId, Guid vendorProductId,
            CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public void Insert(Cart cart) => throw new NotSupportedException();
        public void RemoveItem(CartItem item) => throw new NotSupportedException();
        public void RemoveItems(IEnumerable<CartItem> items) => throw new NotSupportedException();
    }

    private sealed class FakeOperations : IRoutingOperationRepository
    {
        private RoutingOperation? stored;
        public Task<RoutingOperation?> GetAsync(string operation, string idempotencyKey,
            CancellationToken cancellationToken = default) => Task.FromResult(stored);
        public void Insert(RoutingOperation operation) => stored = operation;
    }

    private sealed class FakePricing(FakeUnitOfWork work, Guid? branchId = null) : IPricingQuoteClient
    {
        public int BatchCalls { get; private set; }
        public bool CallInsideTransaction { get; private set; }
        public Task<Result<IReadOnlyList<VerifiedQuote>>> ResolveManyAsync(Guid customerId,
            Guid storeId, IReadOnlyList<VerifiedQuoteRequest> items, string bearer,
            CancellationToken cancellationToken)
        {
            BatchCalls++;
            CallInsideTransaction |= work.InTransaction;
            return Task.FromResult(Result.Success<IReadOnlyList<VerifiedQuote>>(
                [.. items.Select(_ => Quote())]));
        }
        public Task<Result<VerifiedQuote>> ResolveAsync(Guid vendorProductId, int quantity,
            Guid customerId, Guid? storeId, string bearer, CancellationToken cancellationToken) =>
            Task.FromResult(Result.Success(Quote()));
        public Task<Result<IReadOnlyList<ResolvedProductOffer>>> ResolveProductsAsync(Guid customerId,
            Guid storeId, IReadOnlyList<ProductOfferLine> lines, string bearer,
            CancellationToken cancellationToken) => throw new NotSupportedException();
        public Task<Result<VendorBranchMethodRestrictions>> GetMethodRestrictionsAsync(Guid vendorBranchId,
            string bearer, CancellationToken cancellationToken) => throw new NotSupportedException();
        private VerifiedQuote Quote() => new(OfferId, ProductId, VendorId, branchId ?? BranchId, PriceId,
            1000m, 0m, "vendor_price", "vendor-price:test", "Vendor", "IRR", At, At, null,
            1, null, null);
    }

    private sealed class FakeCatalog(FakeUnitOfWork work) : ICatalogRuleClient
    {
        public int BatchCalls { get; private set; }
        public bool CallInsideTransaction { get; private set; }
        public Task<Result<IReadOnlyDictionary<Guid, CatalogDiscountFacts>>> GetManyAsync(
            IReadOnlyList<Guid> productIds, Guid customerId, Guid? storeId, string bearer,
            CancellationToken cancellationToken)
        {
            BatchCalls++;
            CallInsideTransaction |= work.InTransaction;
            IReadOnlyDictionary<Guid, CatalogDiscountFacts> facts =
                new Dictionary<Guid, CatalogDiscountFacts> { [ProductId] = Facts() };
            return Task.FromResult(Result.Success(facts));
        }
        public Task<Result<CatalogDiscountFacts>> GetAsync(Guid productId, Guid customerId,
            Guid? storeId, string bearer, CancellationToken cancellationToken) =>
            Task.FromResult(Result.Success(Facts()));
        private static CatalogDiscountFacts Facts() => new(ProductId, "Product", "SKU", "piece",
            1, 100, 1, 1, 0m, [], null, null);
    }

    private sealed class FakeInventory(FakeUnitOfWork work, decimal available = 100m) : IInventoryAvailabilityClient
    {
        public int BatchCalls { get; private set; }
        public bool CallInsideTransaction { get; private set; }
        public Task<IReadOnlyDictionary<(Guid ProductId, Guid VendorBranchId), decimal>> GetAvailableManyAsync(
            Guid storeId, IReadOnlyCollection<(Guid ProductId, Guid VendorBranchId)> products,
            string bearer, CancellationToken cancellationToken)
        {
            BatchCalls++;
            CallInsideTransaction |= work.InTransaction;
            IReadOnlyDictionary<(Guid ProductId, Guid VendorBranchId), decimal> stock =
                new Dictionary<(Guid ProductId, Guid VendorBranchId), decimal>
                { [(ProductId, BranchId)] = available };
            return Task.FromResult(stock);
        }
        public Task<Result<decimal>> GetAvailableAsync(Guid productId, Guid storeId,
            Guid? vendorBranchId, string bearer, CancellationToken cancellationToken) =>
            Task.FromResult(Result.Success(available));
    }
}
