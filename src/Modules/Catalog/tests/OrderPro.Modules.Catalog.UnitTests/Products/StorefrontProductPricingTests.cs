using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Catalog.Application.Abstractions.Pricing;
using OrderPro.Modules.Catalog.Application.Products.Queries.GetProducts;
using OrderPro.Modules.Catalog.Application.Products.Queries.Shared;
using OrderPro.Modules.Catalog.PublicApi;
using OrderPro.Modules.Customers.PublicApi;
using OrderPro.Modules.Pricing.PublicApi;

namespace OrderPro.Modules.Catalog.UnitTests.Products;

public sealed class StorefrontProductPricingTests
{
    private static readonly Guid StoreId = Guid.Parse("10000000-0000-0000-0000-000000000001");
    private static readonly Guid CustomerId = Guid.Parse("10000000-0000-0000-0000-000000000002");
    private static readonly Guid ProductId = Guid.Parse("10000000-0000-0000-0000-000000000003");
    private static readonly Guid OtherProductId = Guid.Parse("10000000-0000-0000-0000-000000000004");
    private static readonly Guid VendorId = Guid.Parse("10000000-0000-0000-0000-000000000005");
    private static readonly Guid AllowedBranchId = Guid.Parse("10000000-0000-0000-0000-000000000006");
    private static readonly Guid OtherBranchId = Guid.Parse("10000000-0000-0000-0000-000000000007");
    private static readonly Guid VendorProductId = Guid.Parse("10000000-0000-0000-0000-000000000008");
    private static readonly Guid PriceId = Guid.Parse("10000000-0000-0000-0000-000000000009");
    private static readonly DateTime ValidFromUtc = new(2026, 11, 1, 0, 0, 0, DateTimeKind.Utc);
    private static readonly DateTime ValidUntilUtc = new(2026, 12, 1, 0, 0, 0, DateTimeKind.Utc);

    [Fact]
    public void Product_response_keeps_access_request_state_separate_from_price_and_stock()
    {
        var card = new ProductCardResponse
        {
            Id = ProductId,
            Name = "Preview product",
            Price = 1000m,
            FinalPrice = 1000m,
            InStock = null
        };

        var preview = GetProductsItemResponse.From(card, ProductAccessRequestState.ActivationPending);

        Assert.Equal(ProductAccessRequestState.ActivationPending, preview.AccessRequestState);
        Assert.Null(preview.InStock);
        Assert.Equal(1000m, preview.FinalPrice);
        Assert.Equal(ProductAccessRequestState.ActivationRequired, GetProductsItemResponse.From(card).AccessRequestState);
    }

    [Fact]
    public async Task Membership_keeps_store_visitor_and_vendor_scope_before_paging()
    {
        var pricing = new RecordingPricingApi();
        var service = new StorefrontProductPricing(new FakeCustomerApi(), pricing, new FakeCatalogApi(), new RecordingPreview());

        Result<Guid[]> eligible = await service.EligibleProductIdsAsync(
            StoreId, VendorId, AllowedBranchId,
            [ProductId, OtherProductId], new HashSet<Guid> { ProductId }, CancellationToken.None);

        Assert.True(eligible.IsSuccess);
        Assert.Equal([ProductId], eligible.Value);
        Assert.Equal([AllowedBranchId], pricing.SeenBranches);
        Assert.Equal([ProductId], pricing.SeenProductIds);

        Result<Guid[]> forbidden = await service.EligibleProductIdsAsync(
            StoreId, VendorId, Guid.NewGuid(),
            [ProductId], new HashSet<Guid> { ProductId }, CancellationToken.None);
        Assert.True(forbidden.IsSuccess);
        Assert.Empty(forbidden.Value);
    }

    [Fact]
    public async Task Uses_intersected_branch_scope_quantity_and_selected_price_identity()
    {
        var pricing = new RecordingPricingApi();
        var preview = new RecordingPreview();
        var service = new StorefrontProductPricing(new FakeCustomerApi(), pricing, new FakeCatalogApi(), preview);

        Result<StoreProductScope> resolved = await service.ResolveScopeAsync(
            StoreId,
            vendorId: null,
            AllowedBranchId,
            [ProductId, OtherProductId],
            new HashSet<Guid> { ProductId },
            CancellationToken.None);
        Assert.True(resolved.IsSuccess);
        StoreProductScope scope = resolved.Value;

        IReadOnlyList<ProductCardResponse> result = await service.ApplyAsync(
            [Card()],
            new CatalogStorefrontContext(CustomerId, StoreId, [], []),
            scope,
            CustomerId,
            StoreId,
            vendorId: null,
            new Dictionary<Guid, int> { [ProductId] = 7 },
            CancellationToken.None);

        Assert.Equal([AllowedBranchId], pricing.SeenBranches);
        Assert.Equal([ProductId], pricing.SeenProductIds);
        Assert.Equal(7, pricing.SeenQuantity);
        Assert.Equal(1, pricing.SelectedPriceCalls);
        Assert.Equal(0, pricing.LegacyPriceCalls);
        Assert.Equal(VendorProductId, Assert.Single(pricing.SelectedOffers).VendorProductId);
        Assert.Equal(7, preview.SeenQuantity);
        ProductCardResponse product = Assert.Single(result);
        Assert.Equal(1, product.FirstValidOrderQuantity);
        Assert.Equal(VendorId, product.ListedVendorId);
        Assert.Equal(AllowedBranchId, product.ListedVendorBranchId);
        Assert.Equal(VendorProductId, product.ListedVendorProductId);
        Assert.Equal(PriceId, product.ListedPriceId);
        Assert.Equal(StorefrontPriceSources.VendorPrice, product.ListedPriceSource);
        Assert.Equal(VendorId, product.VendorId);
        Assert.Equal(AllowedBranchId, product.VendorBranchId);
        Assert.Equal(VendorProductId, product.VendorProductId);
        Assert.Equal(PriceId, product.PriceId);
        Assert.Equal(StorefrontPriceSources.VendorPrice, product.PriceSource);
        Assert.Equal(ValidFromUtc, product.PriceValidFromUtc);
        Assert.Equal(ValidUntilUtc, product.PriceValidUntilUtc);

        var response = GetProductsItemResponse.From(product);
        Assert.Equal(VendorId, response.VendorId);
        Assert.Equal(AllowedBranchId, response.VendorBranchId);
        Assert.Equal(VendorProductId, response.VendorProductId);
        Assert.Equal(PriceId, response.PriceId);
        Assert.Equal(StorefrontPriceSources.VendorPrice, response.PriceSource);
        Assert.Equal(ValidFromUtc, response.PriceValidFromUtc);
        Assert.Equal(ValidUntilUtc, response.PriceValidUntilUtc);
    }

    [Fact]
    public async Task Catalog_price_fallback_keeps_a_deterministic_orderable_offer_identity()
    {
        var pricing = new RecordingPricingApi { ReturnVendorPrice = false };
        var service = new StorefrontProductPricing(new FakeCustomerApi(), pricing, new FakeCatalogApi(), new RecordingPreview());
        Result<StoreProductScope> resolved = await service.ResolveScopeAsync(
            StoreId,
            vendorId: null,
            visitorVendorBranchId: null,
            [ProductId],
            visitorProductIds: null,
            CancellationToken.None);
        Assert.True(resolved.IsSuccess);
        StoreProductScope scope = resolved.Value;

        ProductCardResponse product = Assert.Single(await service.ApplyAsync(
            [Card()],
            new CatalogStorefrontContext(CustomerId, StoreId, [], []),
            scope,
            CustomerId,
            StoreId,
            vendorId: null,
            quantities: null,
            CancellationToken.None));

        Assert.Equal(VendorId, product.VendorId);
        Assert.Equal(AllowedBranchId, product.VendorBranchId);
        Assert.Equal(VendorProductId, product.VendorProductId);
        Assert.Null(product.PriceId);
        Assert.Equal(StorefrontPriceSources.CatalogBasePrice, product.PriceSource);
        Assert.Null(product.PriceValidFromUtc);
        Assert.Null(product.PriceValidUntilUtc);
    }

    [Fact]
    public async Task Returns_selected_offer_minimum_and_aligned_first_order_quantity()
    {
        var pricing = new RecordingPricingApi { OfferMinimumQuantity = 10, Tiered = true };
        var service = new StorefrontProductPricing(new FakeCustomerApi(), pricing, new FakeCatalogApi(), new RecordingPreview());
        Result<StoreProductScope> resolved = await service.ResolveScopeAsync(
            StoreId,
            vendorId: null,
            visitorVendorBranchId: null,
            [ProductId],
            visitorProductIds: null,
            CancellationToken.None);
        Assert.True(resolved.IsSuccess);
        StoreProductScope scope = resolved.Value;

        ProductCardResponse product = Assert.Single(await service.ApplyAsync(
            [Card() with { MinOrderQuantity = 1, PackSize = 6, FirstValidOrderQuantity = 6 }],
            new CatalogStorefrontContext(CustomerId, StoreId, [], []),
            scope,
            CustomerId,
            StoreId,
            vendorId: null,
            quantities: null,
            CancellationToken.None));

        Assert.Equal(10, product.OfferMinimumQuantity);
        Assert.Equal(10, product.MinOrderQuantity);
        Assert.Equal(12, product.FirstValidOrderQuantity);
        Assert.Equal(12, pricing.SeenQuantity);
        Assert.Equal(900m, product.Price);
        Assert.Equal(VendorProductId, product.VendorProductId);
    }

    [Fact]
    public async Task Prices_each_product_from_its_own_server_scoped_branch()
    {
        var pricing = new RecordingPricingApi();
        var service = new StorefrontProductPricing(new FakeCustomerApi(), pricing, new FakeCatalogApi(), new RecordingPreview());
        var secondOfferId = Guid.Parse("10000000-0000-0000-0000-000000000010");
        StoreProductScope scope = new(
            [ProductId, OtherProductId],
            [new StoreBranchProducts(AllowedBranchId, [ProductId]),
                new StoreBranchProducts(OtherBranchId, [OtherProductId])],
            [new StoreProductOffer(VendorId, AllowedBranchId, ProductId, VendorProductId, 1),
                new StoreProductOffer(VendorId, OtherBranchId, OtherProductId, secondOfferId, 2)]);

        IReadOnlyList<ProductCardResponse> cards = await service.ApplyAsync(
            [Card(), Card() with { Id = OtherProductId }],
            new CatalogStorefrontContext(CustomerId, StoreId, [], []),
            scope, CustomerId, StoreId, vendorId: null, quantities: null, CancellationToken.None);

        Assert.Equal(2, cards.Count);
        Assert.Equal(1, pricing.SelectedPriceCalls);
        Assert.Equal(0, pricing.LegacyPriceCalls);
        Assert.Contains(pricing.SelectedOffers, offer => offer.ProductId == ProductId
            && offer.VendorBranchId == AllowedBranchId && offer.VendorProductId == VendorProductId);
        Assert.Contains(pricing.SelectedOffers, offer => offer.ProductId == OtherProductId
            && offer.VendorBranchId == OtherBranchId && offer.VendorProductId == secondOfferId);
    }

    [Fact]
    public async Task Multiple_branches_for_one_product_are_not_priced()
    {
        var pricing = new RecordingPricingApi();
        var service = new StorefrontProductPricing(new FakeCustomerApi(), pricing, new FakeCatalogApi(), new RecordingPreview());
        StoreProductScope scope = new(
            [ProductId],
            [new StoreBranchProducts(AllowedBranchId, [ProductId]),
                new StoreBranchProducts(OtherBranchId, [ProductId])],
            [new StoreProductOffer(VendorId, AllowedBranchId, ProductId, VendorProductId, 1),
                new StoreProductOffer(VendorId, OtherBranchId, ProductId, Guid.NewGuid(), 2)]);

        IReadOnlyList<ProductCardResponse> cards = await service.ApplyAsync(
            [Card()], new CatalogStorefrontContext(CustomerId, StoreId, [], []),
            scope, CustomerId, StoreId, vendorId: null, quantities: null, CancellationToken.None);

        Assert.Empty(cards);
        Assert.Equal(0, pricing.SelectedPriceCalls);
        Assert.Equal(0, pricing.LegacyPriceCalls);
    }

    private static ProductCardResponse Card() =>
        new()
        {
            Id = ProductId,
            Price = 1000m,
            BasePrice = 1000m,
            FirstValidOrderQuantity = 1,
            PiecesPerCarton = 1,
            Categories = []
        };

    private sealed class FakeCustomerApi : ICustomerApi
    {
        public Task<IReadOnlyList<Guid>> GetStoreVendorBranchIdsAsync(
            Guid storeId,
            CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<Guid>>([AllowedBranchId, OtherBranchId]);

        public Task<Result<IReadOnlyList<CustomerStoreVendorBranch>>> GetStoreVendorBranchesAsync(
            Guid storeId,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(Result.Success<IReadOnlyList<CustomerStoreVendorBranch>>(
            [
                new CustomerStoreVendorBranch(AllowedBranchId, VendorId),
                new CustomerStoreVendorBranch(OtherBranchId, Guid.Parse("10000000-0000-0000-0000-000000000099"))
            ]));

        public Task<bool> IsVendorAssignedToStoreAsync(
            Guid storeId,
            Guid vendorId,
            CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<bool> IsStoreAccessibleAsync(Guid userId, Guid customerId, Guid storeId, CancellationToken cancellationToken = default) =>
            Task.FromResult(true);

        public Task<CustomerStorefrontAudienceLookup> GetStorefrontAudienceAsync(
            Guid userId,
            Guid customerId,
            Guid storeId,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(new CustomerStorefrontAudienceLookup(
                CustomerStorefrontAudienceStatus.Accessible,
                new CustomerStorefrontAudience(customerId, storeId, [], [])));

        public Task<IReadOnlyList<Guid>> GetAssignedCustomerCategoryIdsAsync(Guid customerId, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<Guid>>([]);

        public Task<IReadOnlyList<Guid>> GetAssignedStoreCategoryIdsAsync(Guid storeId, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<Guid>>([]);

        public Task<IReadOnlyDictionary<Guid, string>> GetCustomerNamesAsync(
            IReadOnlyList<Guid> customerIds,
            CancellationToken cancellationToken = default) => EmptyNames();

        public Task<IReadOnlyDictionary<Guid, string>> GetCustomerCategoryNamesAsync(
            IReadOnlyList<Guid> customerCategoryIds,
            CancellationToken cancellationToken = default) => EmptyNames();

        public Task<IReadOnlyDictionary<Guid, string>> GetStoreCategoryNamesAsync(
            IReadOnlyList<Guid> storeCategoryIds,
            CancellationToken cancellationToken = default) => EmptyNames();

        private static Task<IReadOnlyDictionary<Guid, string>> EmptyNames() =>
            Task.FromResult<IReadOnlyDictionary<Guid, string>>(new Dictionary<Guid, string>());

        public Task<ImportCustomersResponse> ImportCustomersAsync(ImportCustomersRequest request, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<ImportStoresResponse> ImportStoresAsync(ImportStoresRequest request, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<ImportStoreVendorBranchesResponse> ImportStoreVendorBranchesAsync(ImportStoreVendorBranchesRequest request, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();
    }

    private sealed class RecordingPricingApi : IPricingApi
    {
        public bool ReturnVendorPrice { get; init; } = true;
        public bool Tiered { get; init; }
        public int OfferMinimumQuantity { get; init; } = 1;
        public Guid[] SeenBranches { get; private set; } = [];
        public Guid[] SeenProductIds { get; private set; } = [];
        public int SeenQuantity { get; private set; }
        public int SelectedPriceCalls { get; private set; }
        public int LegacyPriceCalls { get; private set; }
        public PricingSelectedVendorOffer[] SelectedOffers { get; private set; } = [];

        public Task<IReadOnlyList<PricingVendorListPrice>> GetSelectedVendorListPricesAsync(
            IReadOnlyList<PricingSelectedVendorOffer> offers,
            Guid customerId,
            Guid storeId,
            Guid userId = default,
            bool isVisitorSession = false,
            CancellationToken cancellationToken = default)
        {
            SelectedPriceCalls++;
            SelectedOffers = [.. offers];
            Assert.Equal(CustomerId, customerId);
            Assert.Equal(StoreId, storeId);
            SeenQuantity = offers[0].Quantity;
            if (!ReturnVendorPrice)
            {
                return Task.FromResult<IReadOnlyList<PricingVendorListPrice>>([]);
            }

            return Task.FromResult<IReadOnlyList<PricingVendorListPrice>>(
                [.. offers.Select(selected => new PricingVendorListPrice(
                    selected.ProductId, Tiered && selected.Quantity < 12 ? 1000m : 900m,
                    selected.VendorId, selected.VendorBranchId,
                    selected.VendorProductId, PriceId, ValidFromUtc, ValidUntilUtc))]);
        }

        public Task<Result<IReadOnlyList<PricingSupplyOffer>>> ResolveActiveSupplyPairsAsync(
            IReadOnlyList<PricingSupplyPair> pairs,
            CancellationToken cancellationToken = default)
        {
            SeenBranches = [.. pairs.Select(pair => pair.VendorBranchId).Distinct()];
            SeenProductIds = [.. pairs.Select(pair => pair.ProductId).Distinct()];
            PricingSupplyOffer[] offers =
            [
                .. pairs
                    .Where(pair => pair.ProductId == ProductId && pair.VendorBranchId == AllowedBranchId && pair.VendorId == VendorId)
                    .Select(pair => new PricingSupplyOffer(
                        pair.ProductId, pair.VendorId, pair.VendorBranchId, VendorProductId, OfferMinimumQuantity, "active"))
            ];
            return Task.FromResult(Result.Success<IReadOnlyList<PricingSupplyOffer>>(offers));
        }

        public Task<IReadOnlyList<PricingActiveBranchProduct>> GetActiveBranchProductsAsync(
            IReadOnlyCollection<Guid> vendorBranchIds,
            IReadOnlyCollection<Guid> productIds,
            CancellationToken cancellationToken = default) =>
            throw new InvalidOperationException("cartesian branch products must not be used");

        public Task<IReadOnlyList<VendorLookup>> GetVendorsAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<VendorLookup>>([]);

        public Task<IReadOnlyList<PricingVendorListPrice>> GetVendorListPricesAsync(
            IReadOnlyList<PricingVendorListPriceItem> items,
            Guid? vendorId,
            Guid? customerId,
            Guid? storeId,
            IReadOnlyCollection<Guid> allowedVendorBranchIds,
            Guid userId = default,
            bool isVisitorSession = false,
            CancellationToken cancellationToken = default)
        {
            LegacyPriceCalls++;
            SeenBranches = [.. allowedVendorBranchIds];
            SeenQuantity = items[0].Quantity;
            if (!ReturnVendorPrice)
            {
                return Task.FromResult<IReadOnlyList<PricingVendorListPrice>>([]);
            }

            return Task.FromResult<IReadOnlyList<PricingVendorListPrice>>(
                [new PricingVendorListPrice(
                    ProductId,
                    900m,
                    VendorId,
                    AllowedBranchId,
                    VendorProductId,
                    PriceId,
                    ValidFromUtc,
                    ValidUntilUtc)]);
        }

        public Task<IReadOnlyList<PricingActiveBranchProduct>> GetActiveBranchProductsAsync(IReadOnlyCollection<Guid> vendorBranchIds, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<IReadOnlyList<PricingVendorListPrice>> GetVendorListPricesAsync(IReadOnlyList<PricingVendorListPriceItem> items, Guid? vendorId = null, Guid? customerId = null, Guid? storeId = null, Guid userId = default,
            bool isVisitorSession = false,
            CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<IReadOnlyList<Guid>> GetActiveProductIdsForBranchesAsync(IReadOnlyCollection<Guid> vendorBranchIds, IReadOnlyCollection<Guid> productIds, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<IReadOnlyList<Guid>> GetActiveProductIdsForBranchesAsync(
            IReadOnlyCollection<Guid> vendorBranchIds,
            Guid? vendorId,
            IReadOnlyCollection<Guid>? productIds,
            CancellationToken cancellationToken = default) =>
            throw new InvalidOperationException("cartesian branch product ids must not be used");

        public Task<IReadOnlyList<Guid>> GetActiveProductIdsForVendorAsync(Guid vendorId, CancellationToken cancellationToken = default) =>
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

        public Task<ImportPricingVendorProductsResponse> ImportVendorProductsAsync(ImportPricingVendorProductsRequest request, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<ImportPricingVendorPricesResponse> ImportVendorPricesAsync(ImportPricingVendorPricesRequest request, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();
    }

    private sealed class FakeCatalogApi : ICatalogApi
    {
        public Task<Result<CatalogProductDiscountFacts>> GetProductDiscountFactsAsync(
            Guid productId, Guid customerId, Guid storeId, Guid userId, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<ImportCatalogProductsResponse> ImportProductsAsync(ImportCatalogProductsRequest request, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<ImportCatalogBrandsResponse> ImportBrandsAsync(ImportCatalogBrandsRequest request, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<ImportCatalogCategoriesResponse> ImportCategoriesAsync(ImportCatalogCategoriesRequest request, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<ImportCatalogProductCategoriesResponse> ImportProductCategoriesAsync(ImportCatalogProductCategoriesRequest request, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<IReadOnlyList<CatalogProductLookupItem>> LookupProductsAsync(
            IReadOnlyCollection<Guid> productIds, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<CatalogProductLookupItem>>(
            [
                .. productIds.Where(id => id == ProductId || id == OtherProductId).Select(id => new CatalogProductLookupItem(
                    id, "Product", "SKU", 1, 0, 1, 1000m, VendorId: VendorId, IsActive: true))
            ]);
    }

    private sealed class RecordingPreview : IProductPricePreview
    {
        public int SeenQuantity { get; private set; }

        public Task<Result<IReadOnlyList<CatalogPricePreviewResult>>> PreviewManyAsync(
            IReadOnlyList<CatalogPricePreviewItem> items,
            Guid? customerId,
            IReadOnlyList<Guid> customerCategoryIds,
            IReadOnlyList<Guid> storeCategoryIds,
            Guid? vendorId,
            CancellationToken cancellationToken)
        {
            SeenQuantity = items[0].Quantity;
            return Task.FromResult(Result.Success<IReadOnlyList<CatalogPricePreviewResult>>([]));
        }
    }
}
