using OrderPro.Modules.Ordering.Domain.Carts;
using OrderPro.Modules.Ordering.Domain.Carts.CartItems;
using OrderPro.Modules.Ordering.Domain.Carts.CartVolumeGiftChoices;
using OrderPro.Modules.Ordering.Domain.RoutingOperations;
using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Ordering.Application.Carts;
using OrderPro.Modules.Ordering.Application.Abstractions.Catalog;
using OrderPro.Modules.Ordering.Application.Abstractions.Data;
using OrderPro.Modules.Ordering.Application.Carts.Commands.AddCartItem;
using OrderPro.Modules.Ordering.Application.Carts.Commands.AddProductsToCart;
using OrderPro.Modules.Ordering.Application.Carts.Queries.GetCart;
using OrderPro.Modules.Catalog.PublicApi;
using OrderPro.Modules.Inventory.PublicApi;
using OrderPro.Modules.Pricing.PublicApi;

namespace OrderPro.Modules.Ordering.UnitTests.Carts;

public sealed class AddActiveProductToCartTests
{
    private static readonly Guid UserId = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");
    private static readonly Guid CustomerId = Guid.Parse("4ca3af39-a1fb-4902-b7f4-6ecfc2ccc769");
    private static readonly Guid StoreId = Guid.Parse("be59bda7-c8f1-440f-bad0-c7467a149e5a");
    private static readonly Guid ProductId = Guid.Parse("9bd99883-a077-43e6-8e59-97c9f04a3854");
    private static readonly DateTime At = new(2026, 11, 10, 0, 0, 0, DateTimeKind.Utc);

    [Fact]
    public async Task Add_item_with_stock_returns_the_cart()
    {
        Result<CartResponse> result = await AddItem(Result.Success(5m), offer: true);

        Assert.True(result.IsSuccess);
        Assert.NotEqual(ErrorType.Failure, result.IsFailure ? result.Error.Type : ErrorType.Problem);
    }

    [Fact]
    public async Task Add_products_with_stock_returns_the_cart()
    {
        Result<ReorderResultResponse> result = await AddProducts(Result.Success(5m), offer: true);

        Assert.True(result.IsSuccess);
        Assert.Contains(result.Value.Added, line => line.ProductId == ProductId);
    }

    [Fact]
    public async Task Add_products_reuses_the_selected_offer_for_the_final_quantity()
    {
        var pricing = new MemoryPricing(true);
        AddProductsToCartCommandHandler handler = new(
            new MemoryCarts(OwnedCart()), new MemoryOperations(), pricing,
            new MemoryFacts(), new MemoryInventory(Result.Success(5m)),
            new ImmediateUnitOfWork(), new FixedClock());

        Result<ReorderResultResponse> result = await handler.Handle(
            new AddProductsToCartCommand(UserId, "token", CustomerId, StoreId,
                [new ProductCartLine(ProductId, 1)], "add"), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(1, pricing.DiscoveryCalls);
        Assert.Equal(0, pricing.SelectedOfferCalls);
        Assert.Equal(0, pricing.StandaloneQuoteCalls);
    }

    [Fact]
    public async Task Repeating_add_products_with_the_same_idempotency_key_does_not_add_or_increment_again()
    {
        Cart cart = OwnedCart();
        var operations = new MemoryOperations();
        AddProductsToCartCommandHandler handler = new(
            new MemoryCarts(cart), operations, new MemoryPricing(true),
            new MemoryFacts(), new MemoryInventory(Result.Success(5m)),
            new ImmediateUnitOfWork(), new FixedClock());
        AddProductsToCartCommand command = new(
            UserId,
            "token",
            CustomerId,
            StoreId,
            [new ProductCartLine(ProductId, 1)],
            "same-request");

        Result<ReorderResultResponse> first = await handler.Handle(command, CancellationToken.None);
        Result<ReorderResultResponse> replay = await handler.Handle(command, CancellationToken.None);

        Assert.True(first.IsSuccess);
        Assert.False(first.Value.Replayed);
        Assert.True(replay.IsSuccess);
        Assert.True(replay.Value.Replayed);
        CartItem item = Assert.Single(cart.Items);
        Assert.Equal(1, item.Quantity);
    }

    [Fact]
    public async Task First_add_and_quantity_increase_reprice_the_selected_offer_at_the_combined_pack_quantity()
    {
        Cart cart = OwnedCart();
        var pricing = new MemoryPricing(true) { Tiered = true };
        AddProductsToCartCommandHandler handler = new(
            new MemoryCarts(cart), new MemoryOperations(), pricing,
            new MemoryFacts(packSize: 6), new MemoryInventory(Result.Success(50m)),
            new ImmediateUnitOfWork(), new FixedClock());

        Result<ReorderResultResponse> first = await handler.Handle(
            new AddProductsToCartCommand(UserId, "token", CustomerId, StoreId,
                [new ProductCartLine(ProductId, 12)], "first"), CancellationToken.None);
        Assert.True(first.IsSuccess);
        Assert.Equal(12, Assert.Single(cart.Items).Quantity);

        Result<ReorderResultResponse> increased = await handler.Handle(
            new AddProductsToCartCommand(UserId, "token", CustomerId, StoreId,
                [new ProductCartLine(ProductId, 6)], "increase"), CancellationToken.None);
        Assert.True(increased.IsSuccess);
        Assert.Equal(18, Assert.Single(cart.Items).Quantity);
        Assert.Equal(800, Assert.Single(cart.Items).UnitPriceMinorUnits);
        Assert.Equal([18], pricing.SelectedQuantities);
        Assert.Equal(2, pricing.DiscoveryCalls);
        Assert.Equal(1, pricing.SelectedOfferCalls);
        Assert.Equal(0, pricing.StandaloneQuoteCalls);
    }

    [Fact]
    public async Task Add_products_rejects_a_quantity_that_is_not_a_pack_multiple()
    {
        Cart cart = OwnedCart();
        AddProductsToCartCommandHandler handler = new(
            new MemoryCarts(cart), new MemoryOperations(), new MemoryPricing(true),
            new MemoryFacts(packSize: 6), new MemoryInventory(Result.Success(50m)),
            new ImmediateUnitOfWork(), new FixedClock());

        Result<ReorderResultResponse> result = await handler.Handle(
            new AddProductsToCartCommand(UserId, "token", CustomerId, StoreId,
                [new ProductCartLine(ProductId, 10)], "unaligned"), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Empty(cart.Items);
        Assert.Contains(result.Value.Skipped, line => line.ProductId == ProductId);
    }

    [Fact]
    public async Task Add_item_without_stock_is_insufficient_stock()
    {
        Result<CartResponse> result = await AddItem(Result.Success(0m), offer: true);

        AssertProblem(result, CartErrors.InsufficientStock.Code);
    }

    [Fact]
    public async Task Add_products_without_stock_is_insufficient_stock()
    {
        Result<ReorderResultResponse> result = await AddProducts(Result.Success(0m), offer: true);

        AssertProblem(result, CartErrors.InsufficientStock.Code);
    }

    [Fact]
    public async Task Add_products_partial_stock_failures_skip_line_instead_of_failing_batch()
    {
        AddProductsToCartCommandHandler handler = new(
            new MemoryCarts(OwnedCart()),
            new MemoryOperations(),
            new MemoryPricing(offer: true),
            new MemoryFacts(),
            new MemoryInventory(Result.Success(0m)),
            new ImmediateUnitOfWork(),
            new FixedClock());

        Result<ReorderResultResponse> result = await handler.Handle(
            new AddProductsToCartCommand(
                UserId,
                "token",
                CustomerId,
                StoreId,
                [new ProductCartLine(ProductId, 1)],
                "partial-add",
                AllowPartialStockFailures: true),
            CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Empty(result.Value.Added);
        Assert.Contains(
            result.Value.Skipped,
            line => line.ProductId == ProductId && line.ReasonCode == CartErrors.InsufficientStock.Code);
    }

    [Fact]
    public async Task Add_item_forbidden_inventory_is_403_not_500()
    {
        Result<CartResponse> result = await AddItem(
            Result.Failure<decimal>(CartErrors.InventoryForbidden),
            offer: true);

        Assert.Equal(CartErrors.InventoryForbidden.Code, result.Error.Code);
        Assert.Equal(ErrorType.Forbidden, result.Error.Type);
        Assert.NotEqual(ErrorType.Failure, result.Error.Type);
    }

    [Fact]
    public async Task Add_products_forbidden_inventory_is_403_not_500()
    {
        Result<ReorderResultResponse> result = await AddProducts(
            Result.Failure<decimal>(CartErrors.InventoryForbidden),
            offer: true);

        Assert.Equal(CartErrors.InventoryForbidden.Code, result.Error.Code);
        Assert.Equal(ErrorType.Forbidden, result.Error.Type);
    }

    [Fact]
    public async Task Add_item_inactive_product_is_offer_unavailable()
    {
        Result<CartResponse> result = await AddItem(Result.Success(5m), offer: false);

        AssertProblem(result, CartErrors.OfferUnavailable.Code);
    }

    [Fact]
    public async Task Add_products_inactive_product_is_skipped_without_an_internal_error()
    {
        Result<ReorderResultResponse> result = await AddProducts(Result.Success(5m), offer: false);

        Assert.True(result.IsSuccess);
        Assert.Empty(result.Value.Added);
        Assert.Contains(result.Value.Skipped, line => line.ProductId == ProductId);
    }

    private static async Task<Result<CartResponse>> AddItem(Result<decimal> stock, bool offer)
    {
        Cart cart = OwnedCart();
        AddCartItemCommandHandler handler = new(
            new MemoryCarts(cart),
            new MemoryOperations(),
            new MemoryPricing(offer),
            new MemoryFacts(),
            new MemoryInventory(stock),
            new ImmediateUnitOfWork(),
            new FixedClock());
        return await handler.Handle(
            new AddCartItemCommand(UserId, "token", cart.Id, ProductId, 1, "add"),
            CancellationToken.None);
    }

    private static async Task<Result<ReorderResultResponse>> AddProducts(Result<decimal> stock, bool offer)
    {
        AddProductsToCartCommandHandler handler = new(
            new MemoryCarts(OwnedCart()),
            new MemoryOperations(),
            new MemoryPricing(offer),
            new MemoryFacts(),
            new MemoryInventory(stock),
            new ImmediateUnitOfWork(),
            new FixedClock());
        return await handler.Handle(
            new AddProductsToCartCommand(
                UserId,
                "token",
                CustomerId,
                StoreId,
                [new ProductCartLine(ProductId, 1)],
                "add"),
            CancellationToken.None);
    }

    private static Cart OwnedCart() => Cart.Create(UserId, CustomerId, StoreId, At).Value;

    private static void AssertProblem<T>(Result<T> result, string code)
    {
        Assert.True(result.IsFailure);
        Assert.Equal(code, result.Error.Code);
        Assert.Equal(ErrorType.Problem, result.Error.Type);
        Assert.NotEqual(ErrorType.Failure, result.Error.Type);
    }

    private sealed class FixedClock : IDateTimeProvider
    {
        public DateTime UtcNow => At;

        public DateTime Now => At;
    }

    private sealed class ImmediateUnitOfWork : IUnitOfWork
    {
        public Task<int> SaveChangesAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult(0);

        public Task<Result> SaveAsync(
            Error concurrencyError,
            Error conflictError,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(Result.Success());

        public async Task<Result<T>> ExecuteSerializableAsync<T>(
            Func<CancellationToken, Task<Result<T>>> action,
            Error concurrencyError,
            Error conflictError,
            CancellationToken cancellationToken = default) =>
            await action(cancellationToken);

        public async Task<Result> ExecuteSerializableAsync(
            Func<CancellationToken, Task<Result>> action,
            Error concurrencyError,
            Error conflictError,
            CancellationToken cancellationToken = default) =>
            await action(cancellationToken);
    }

    private sealed class MemoryOperations : IRoutingOperationRepository
    {
        private RoutingOperation? stored;

        public Task<RoutingOperation?> GetAsync(
            string operation,
            string idempotencyKey,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(stored is not null
                && stored.Operation == operation
                && stored.IdempotencyKey == idempotencyKey
                    ? stored
                    : null);

        public void Insert(RoutingOperation operation)
        {
            stored = operation;
        }
    }

    private sealed class MemoryInventory(Result<decimal> stock) : IInventoryApi
    {
        public Task<IReadOnlyDictionary<Guid, bool>> GetPositiveStockMapAsync(
            Guid storeId,
            IReadOnlyList<InventoryBranchProductScope> branchProducts,
            CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<Result<decimal>> GetAvailableQuantityAsync(
            Guid productId,
            Guid storeId,
            Guid? vendorBranchId = null,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(stock);
    }

    private sealed class MemoryFacts(int packSize = 1) : ICatalogRuleClient, ICatalogApi
    {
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

        public Task<Result<CatalogProductDiscountFacts>> GetProductDiscountFactsAsync(
            Guid productId,
            Guid customerId,
            Guid storeId,
            Guid userId,
            CancellationToken cancellationToken = default)
        {
            CatalogDiscountFacts facts = Facts();
            return Task.FromResult(Result.Success(new CatalogProductDiscountFacts(
                facts.ProductId,
                facts.ProductName,
                facts.ProductSku,
                facts.Unit,
                facts.MinOrderQuantity,
                facts.MaxOrderQuantity,
                facts.PackSize,
                facts.PiecesPerCarton,
                facts.TaxPercent,
                facts.CategoryIds,
                facts.AllowedPaymentMethodIds,
                facts.AllowedDeliveryMethodIds)));
        }

        public Task<Result<IReadOnlyDictionary<Guid, CatalogDiscountFacts>>> GetManyAsync(
            IReadOnlyList<Guid> productIds,
            Guid customerId,
            Guid? storeId,
            string bearer,
            CancellationToken cancellationToken) =>
            Task.FromResult(Result.Success<IReadOnlyDictionary<Guid, CatalogDiscountFacts>>(
                new Dictionary<Guid, CatalogDiscountFacts>()));

        public Task<Result<CatalogDiscountFacts>> GetAsync(
            Guid productId,
            Guid customerId,
            Guid? storeId,
            string bearer,
            CancellationToken cancellationToken) =>
            Task.FromResult(Result.Success(Facts()));

        private CatalogDiscountFacts Facts() =>
            new(ProductId, "QA", "SKU", "piece", 1, 0, packSize, 1, 0m, [], null, null);
    }

    private sealed class MemoryPricing(bool offer) : IPricingApi
    {
        public bool Tiered { get; init; }
        public List<int> SelectedQuantities { get; } = [];
        public int DiscoveryCalls { get; private set; }
        public int SelectedOfferCalls { get; private set; }
        public int StandaloneQuoteCalls { get; private set; }
        public Task<ImportPricingVendorProductsResponse> ImportVendorProductsAsync(
            ImportPricingVendorProductsRequest request,
            CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<ImportPricingVendorPricesResponse> ImportVendorPricesAsync(
            ImportPricingVendorPricesRequest request,
            CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<IReadOnlyList<VendorLookup>> GetVendorsAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<VendorLookup>>([]);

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

        public Task<Result<IReadOnlyList<PricingResolvedProductOffer>>> ResolveProductOffersAsync(
            Guid customerId,
            Guid storeId,
            IReadOnlyList<PricingProductOfferLine> lines,
            string accessToken,
            Guid userId = default,
            bool isVisitorSession = false,
            CancellationToken cancellationToken = default)
        {
            DiscoveryCalls++;
            PricingVerifiedOffer? discoveredOffer = offer ? PublicQuote() : null;
            if (discoveredOffer is not null && Tiered)
            {
                discoveredOffer = discoveredOffer with { OfferMinimumQuantity = 10, SellPrice = 1000m };
            }

            IReadOnlyList<PricingResolvedProductOffer> resolved =
            [
                new(ProductId, lines[0].Quantity, discoveredOffer, offer ? null : "offer_unavailable")
            ];
            return Task.FromResult(Result.Success(resolved));
        }

        public Task<Result<PricingVerifiedOffer>> ResolveVerifiedOfferAsync(
            Guid vendorProductId,
            int quantity,
            Guid customerId,
            Guid? storeId,
            string accessToken,
            Guid userId = default,
            bool isVisitorSession = false,
            CancellationToken cancellationToken = default)
        {
            StandaloneQuoteCalls++;
            return Task.FromResult(Result.Success(PublicQuote()));
        }

        public Task<Result<PricingVerifiedOffer>> ResolveSelectedOfferForCartAsync(
            PricingVerifiedOffer selectedOffer,
            int quantity,
            Guid customerId,
            Guid storeId,
            string accessToken,
            Guid userId = default,
            bool isVisitorSession = false,
            CancellationToken cancellationToken = default)
        {
            SelectedOfferCalls++;
            SelectedQuantities.Add(quantity);
            decimal tierPrice = quantity >= 18 ? 800m : 900m;
            PricingVerifiedOffer verified = Tiered
                ? selectedOffer with { SellPrice = tierPrice }
                : selectedOffer;
            return Task.FromResult(Result.Success(verified));
        }

        private static PricingVerifiedOffer PublicQuote() =>
            new(
                Guid.Parse("11111111-1111-1111-1111-111111111111"),
                ProductId,
                Guid.Parse("22222222-2222-2222-2222-222222222222"),
                Guid.Parse("33333333-3333-3333-3333-333333333333"),
                Guid.Parse("44444444-4444-4444-4444-444444444444"),
                1000m,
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
    }

    private sealed class MemoryCarts(Cart cart) : ICartRepository
    {
        public Task<Cart?> GetAsync(Guid id, CancellationToken cancellationToken = default) =>
            Task.FromResult<Cart?>(cart);

        public Task<Cart?> GetOwnedAsync(Guid userId, Guid id, CancellationToken cancellationToken = default) =>
            Task.FromResult<Cart?>(id == cart.Id ? cart : null);

        public Task<Cart?> GetByOwnerScopeAsync(
            Guid userId,
            Guid customerId,
            Guid? storeId,
            CancellationToken cancellationToken = default) =>
            Task.FromResult<Cart?>(cart);

        public Task<IReadOnlyList<Cart>> ListOwnedAsync(Guid userId, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<Cart>>([cart]);

        public Task<CartItem?> GetItemAsync(Guid cartId, Guid itemId, CancellationToken cancellationToken = default) =>
            Task.FromResult<CartItem?>(null);

        public Task<CartItem?> GetItemByOfferAsync(
            Guid cartId,
            Guid productId,
            Guid? vendorBranchId,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(cart.Items.FirstOrDefault(item => item.ProductId == productId
                && item.VendorBranchId == vendorBranchId));

        public Task<CartItem?> GetItemByVendorProductAsync(
            Guid cartId,
            Guid vendorProductId,
            CancellationToken cancellationToken = default) =>
            Task.FromResult<CartItem?>(null);

        public Task<IReadOnlyList<CartItem>> ListItemsAsync(Guid cartId, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<CartItem>>([]);

        public void Insert(Cart cart)
        {
        }

        public void InsertItem(CartItem item)
        {
        }

        public void RemoveItem(CartItem item)
        {
        }

        public void RemoveItems(IEnumerable<CartItem> items)
        {
        }

        public Task<IReadOnlyList<CartVolumeGiftChoice>> ListVolumeGiftChoicesAsync(
            Guid cartId, Guid vendorBranchId, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<CartVolumeGiftChoice>>([]);

        public void UpsertVolumeGiftChoice(CartVolumeGiftChoice choice)
        {
        }
    }
}
