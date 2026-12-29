using System.Diagnostics;
using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Catalog.PublicApi;
using OrderPro.Modules.Inventory.PublicApi;
using OrderPro.Modules.Ordering.Application.Abstractions.Data;
using OrderPro.Modules.Ordering.Application.Carts.Commands.AddProductsToCart;
using OrderPro.Modules.Ordering.Domain.Carts;
using OrderPro.Modules.Ordering.Domain.Carts.CartItems;
using OrderPro.Modules.Ordering.Domain.Carts.CartVolumeGiftChoices;
using OrderPro.Modules.Ordering.Domain.RoutingOperations;
using OrderPro.Modules.Pricing.PublicApi;

namespace OrderPro.Modules.Ordering.UnitTests.CommerceBaseline;

public sealed class CommerceBaselineMeasurementTests
{
    [Theory]
    [InlineData(1)]
    [InlineData(25)]
    [InlineData(100)]
    [InlineData(101)]
    public async Task Add_products_records_internal_call_counts_for_cart_sizes(int lineCount)
    {
        Cart cart = Cart.Create(
            CommerceBaselineFixtures.UserA,
            CommerceBaselineFixtures.CustomerA,
            CommerceBaselineFixtures.Store1,
            CommerceBaselineFixtures.ClockUtc).Value;
        var pricing = new CountingPricing();
        var catalog = new CountingCatalog();
        var inventory = new CountingInventory();
        AddProductsToCartCommandHandler handler = new(
            new MemoryCarts(cart),
            new MemoryOperations(),
            pricing,
            catalog,
            inventory,
            new ImmediateUnitOfWork(),
            new FixedClock());
        ProductCartLine[] lines =
        [
            .. Enumerable.Range(0, lineCount).Select(index => new ProductCartLine(ProductId(index), 12))
        ];

        await handler.Handle(
            new AddProductsToCartCommand(
                CommerceBaselineFixtures.UserA,
                "token",
                CommerceBaselineFixtures.CustomerA,
                CommerceBaselineFixtures.Store1,
                lines,
                $"warmup-{lineCount}"),
            CancellationToken.None);

        pricing.Reset();
        catalog.Reset();
        inventory.Reset();
        Cart measuredCart = Cart.Create(
            CommerceBaselineFixtures.UserA,
            CommerceBaselineFixtures.CustomerA,
            CommerceBaselineFixtures.Store1,
            CommerceBaselineFixtures.ClockUtc).Value;
        handler = new(
            new MemoryCarts(measuredCart),
            new MemoryOperations(),
            pricing,
            catalog,
            inventory,
            new ImmediateUnitOfWork(),
            new FixedClock());

        var watch = Stopwatch.StartNew();
        Result<ReorderResultResponse> result = await handler.Handle(
            new AddProductsToCartCommand(
                CommerceBaselineFixtures.UserA,
                "token",
                CommerceBaselineFixtures.CustomerA,
                CommerceBaselineFixtures.Store1,
                lines,
                $"measure-{lineCount}"),
            CancellationToken.None);
        watch.Stop();

        Assert.True(result.IsSuccess);
        Assert.Equal(lineCount, result.Value.Added.Count);
        Assert.Equal(1, pricing.DiscoveryCalls);
        Assert.Equal(0, pricing.SelectedOfferCalls);
        Assert.Equal(lineCount <= 100 ? 1 : 2, catalog.FactBatchCalls);
        Assert.Equal(0, catalog.FactSingleCalls);
        Assert.Equal(0, inventory.AvailableCalls);
        Assert.Equal(1, inventory.LookupCalls);
        Console.WriteLine(
            $"commerce-baseline add-products lines={lineCount} sql=not-measured discovery={pricing.DiscoveryCalls} selectedQuotes={pricing.SelectedOfferCalls} catalogFactBatches={catalog.FactBatchCalls} catalogFactSingles={catalog.FactSingleCalls} inventoryAvailable={inventory.AvailableCalls} inventoryLookups={inventory.LookupCalls} engine=not-in-this-handler warmup=1 elapsedMs={watch.Elapsed.TotalMilliseconds:F3} runtime=in-process-fakes");
    }

    private static Guid ProductId(int index) =>
        Guid.Parse($"60000000-0000-4000-8000-{index + 1:D12}");

    private sealed class FixedClock : IDateTimeProvider
    {
        public DateTime UtcNow => CommerceBaselineFixtures.ClockUtc;
        public DateTime Now => CommerceBaselineFixtures.ClockUtc;
    }

    private sealed class ImmediateUnitOfWork : IUnitOfWork
    {
        public Task<int> SaveChangesAsync(CancellationToken cancellationToken = default) => Task.FromResult(0);

        public Task<Result> SaveAsync(Error concurrencyError, Error conflictError, CancellationToken cancellationToken = default) =>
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

        public Task<RoutingOperation?> GetAsync(string operation, string idempotencyKey, CancellationToken cancellationToken = default) =>
            Task.FromResult(stored is not null && stored.Operation == operation && stored.IdempotencyKey == idempotencyKey ? stored : null);

        public void Insert(RoutingOperation operation) => stored = operation;
    }

    private sealed class MemoryCarts(Cart cart) : ICartRepository
    {
        public Task<Cart?> GetAsync(Guid id, CancellationToken cancellationToken = default) => Task.FromResult<Cart?>(cart);
        public Task<Cart?> GetOwnedAsync(Guid userId, Guid id, CancellationToken cancellationToken = default) => Task.FromResult<Cart?>(cart);
        public Task<Cart?> GetByOwnerScopeAsync(Guid userId, Guid customerId, Guid? storeId, CancellationToken cancellationToken = default) => Task.FromResult<Cart?>(cart);
        public Task<IReadOnlyList<Cart>> ListOwnedAsync(Guid userId, CancellationToken cancellationToken = default) => Task.FromResult<IReadOnlyList<Cart>>([cart]);
        public Task<CartItem?> GetItemAsync(Guid cartId, Guid itemId, CancellationToken cancellationToken = default) => Task.FromResult<CartItem?>(null);
        public Task<CartItem?> GetItemByOfferAsync(Guid cartId, Guid productId, Guid? vendorBranchId, CancellationToken cancellationToken = default) =>
            Task.FromResult(cart.Items.FirstOrDefault(item => item.ProductId == productId && item.VendorBranchId == vendorBranchId));
        public Task<CartItem?> GetItemByVendorProductAsync(Guid cartId, Guid vendorProductId, CancellationToken cancellationToken = default) => Task.FromResult<CartItem?>(null);
        public Task<IReadOnlyList<CartItem>> ListItemsAsync(Guid cartId, CancellationToken cancellationToken = default) => Task.FromResult<IReadOnlyList<CartItem>>([.. cart.Items]);
        public void Insert(Cart cart) { }
        public void InsertItem(CartItem item) { }
        public void RemoveItem(CartItem item) { }
        public void RemoveItems(IEnumerable<CartItem> items) { }
        public Task<IReadOnlyList<CartVolumeGiftChoice>> ListVolumeGiftChoicesAsync(Guid cartId, Guid vendorBranchId, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<CartVolumeGiftChoice>>([]);
        public void UpsertVolumeGiftChoice(CartVolumeGiftChoice choice) { }
    }

    private sealed class CountingInventory : IInventoryApi
    {
        public int AvailableCalls { get; private set; }
        public int LookupCalls { get; private set; }
        public void Reset()
        {
            AvailableCalls = 0;
            LookupCalls = 0;
        }

        public Task<Result<decimal>> GetAvailableQuantityAsync(Guid productId, Guid storeId, Guid? vendorBranchId = null, CancellationToken cancellationToken = default)
        {
            AvailableCalls++;
            Assert.Equal(CommerceBaselineFixtures.BranchA1, vendorBranchId);
            return Task.FromResult(Result.Success(10_000m));
        }

        public Task<InventoryAvailabilityLookup> LookupAvailableQuantitiesAsync(
            Guid storeId,
            IReadOnlyCollection<InventoryAvailabilityKey> keys,
            CancellationToken cancellationToken = default)
        {
            LookupCalls++;
            var quantities = new Dictionary<InventoryAvailabilityKey, decimal>();
            foreach (InventoryAvailabilityKey key in keys)
            {
                Assert.Equal(CommerceBaselineFixtures.BranchA1, key.VendorBranchId);
                quantities[key] = 10_000m;
            }

            return Task.FromResult(new InventoryAvailabilityLookup(quantities, new HashSet<InventoryAvailabilityKey>())
            {
                BatchCount = 1
            });
        }

        public Task<IReadOnlyDictionary<Guid, bool>> GetPositiveStockMapAsync(Guid storeId, IReadOnlyList<InventoryBranchProductScope> branchProducts, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();
    }

    private sealed class CountingCatalog : ICatalogApi
    {
        public int FactBatchCalls { get; private set; }
        public int FactSingleCalls { get; private set; }
        public void Reset()
        {
            FactBatchCalls = 0;
            FactSingleCalls = 0;
        }

        public Task<ImportCatalogProductsResponse> ImportProductsAsync(ImportCatalogProductsRequest request, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<ImportCatalogBrandsResponse> ImportBrandsAsync(ImportCatalogBrandsRequest request, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<ImportCatalogCategoriesResponse> ImportCategoriesAsync(ImportCatalogCategoriesRequest request, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<ImportCatalogProductCategoriesResponse> ImportProductCategoriesAsync(ImportCatalogProductCategoriesRequest request, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<IReadOnlyList<CatalogProductLookupItem>> LookupProductsAsync(IReadOnlyCollection<Guid> productIds, CancellationToken cancellationToken = default) => throw new NotSupportedException();

        public Task<Result<CatalogProductDiscountFacts>> GetProductDiscountFactsAsync(Guid productId, Guid customerId, Guid storeId, Guid userId, CancellationToken cancellationToken = default)
        {
            FactSingleCalls++;
            return Task.FromResult(Result.Success(Facts(productId)));
        }

        public Task<Result<IReadOnlyList<CatalogProductDiscountFacts>>> GetProductDiscountFactsManyAsync(
            IReadOnlyList<Guid> productIds,
            Guid customerId,
            Guid storeId,
            Guid userId,
            CancellationToken cancellationToken = default)
        {
            FactBatchCalls++;
            return Task.FromResult(Result.Success<IReadOnlyList<CatalogProductDiscountFacts>>([.. productIds.Select(Facts)]));
        }

        private static CatalogProductDiscountFacts Facts(Guid productId) =>
            new(productId, "P", "SKU", "piece", 1, 0, 1, 12, 10m, [], null, null, CommerceBaselineFixtures.CompanyA);
    }

    private sealed class CountingPricing : IPricingApi
    {
        public int DiscoveryCalls { get; private set; }
        public int SelectedOfferCalls { get; private set; }
        public void Reset()
        {
            DiscoveryCalls = 0;
            SelectedOfferCalls = 0;
        }

        public Task<ImportPricingVendorProductsResponse> ImportVendorProductsAsync(ImportPricingVendorProductsRequest request, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<ImportPricingVendorPricesResponse> ImportVendorPricesAsync(ImportPricingVendorPricesRequest request, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<IReadOnlyList<VendorLookup>> GetVendorsAsync(CancellationToken cancellationToken = default) => Task.FromResult<IReadOnlyList<VendorLookup>>([]);
        public Task<IReadOnlyList<PricingVendorListPrice>> GetVendorListPricesAsync(IReadOnlyList<PricingVendorListPriceItem> items, Guid? vendorId = null, Guid? customerId = null, Guid? storeId = null, Guid userId = default, bool isVisitorSession = false, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<IReadOnlyList<PricingVendorListPrice>> GetVendorListPricesAsync(IReadOnlyList<PricingVendorListPriceItem> items, Guid? vendorId, Guid? customerId, Guid? storeId, IReadOnlyCollection<Guid> allowedVendorBranchIds, Guid userId = default, bool isVisitorSession = false, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<IReadOnlyList<Guid>> GetActiveProductIdsForBranchesAsync(IReadOnlyCollection<Guid> vendorBranchIds, IReadOnlyCollection<Guid> productIds, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<IReadOnlyList<Guid>> GetActiveProductIdsForVendorAsync(Guid vendorId, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<IReadOnlyList<PricingActiveBranchProduct>> GetActiveVendorOffersAsync(Guid vendorId, IReadOnlyCollection<Guid> productIds, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<PricingBranchProductIdsLookup> GetActiveProductIdsForBranchAsync(Guid vendorBranchId, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<IReadOnlyList<PricingActiveBranchProduct>> GetActiveBranchProductsAsync(IReadOnlyCollection<Guid> vendorBranchIds, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<IReadOnlyList<PricingActiveBranchProduct>> GetActiveBranchProductsAsync(IReadOnlyCollection<Guid> vendorBranchIds, IReadOnlyCollection<Guid> productIds, CancellationToken cancellationToken = default) => throw new NotSupportedException();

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
            return Task.FromResult(Result.Success<IReadOnlyList<PricingResolvedProductOffer>>(
                [.. lines.Select(line => new PricingResolvedProductOffer(line.ProductId, line.Quantity, Quote(line.ProductId), null))]));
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
            return Task.FromResult(Result.Success(selectedOffer));
        }

        private static PricingVerifiedOffer Quote(Guid productId) =>
            new(
                Guid.Parse("90000000-0000-4000-8000-000000000001"),
                productId,
                CommerceBaselineFixtures.CompanyA,
                CommerceBaselineFixtures.BranchA1,
                CommerceBaselineFixtures.PriceCustomer,
                1000m,
                0m,
                "vendor_price",
                "vendor-price:baseline",
                "CompanyA",
                "IRR",
                CommerceBaselineFixtures.ClockUtc,
                CommerceBaselineFixtures.ClockUtc.AddDays(-1),
                CommerceBaselineFixtures.ClockUtc.AddDays(1),
                1,
                null,
                null);
    }
}
