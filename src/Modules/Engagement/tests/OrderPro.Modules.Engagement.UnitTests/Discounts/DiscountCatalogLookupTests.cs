using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Catalog.PublicApi;
using OrderPro.Modules.Engagement.Application.Discounts.Shared;
using OrderPro.Modules.Engagement.Domain.Discounts;

namespace OrderPro.Modules.Engagement.UnitTests.Discounts;

public sealed class DiscountCatalogLookupTests
{
    [Fact]
    public async Task Volume_scheme_with_1000_shared_tier_products_requests_each_id_once()
    {
        var vendorId = Guid.Parse("11111111-1111-1111-1111-111111111111");
        Guid[] eligible = [.. Enumerable.Range(1, 1000).Select(ProductId)];
        Guid giftId = ProductId(1001);
        Guid[] gifts = [giftId, eligible[0]];
        DiscountTierInput[] tiers =
        [
            CartonTier(1, eligible),
            CartonTier(2, eligible),
            UnitTier(3, eligible, gifts)
        ];

        Guid[] collectedEligible = VolumeTierProducts.CollectEligible(tiers);
        Guid[] collectedGifts = VolumeTierProducts.CollectGifts(tiers);
        Guid[] collectedCarton = VolumeTierProducts.CollectCarton(tiers);
        Assert.Equal(1000, collectedEligible.Length);
        Assert.Equal(1000, collectedCarton.Length);
        Assert.Contains(giftId, collectedGifts);

        var catalog = new CountingCatalogApi(
        [
            .. eligible.Select(id => Item(id, vendorId, piecesPerCarton: 12)),
            Item(giftId, vendorId, piecesPerCarton: 6)
        ]);

        Result<DiscountCatalogProducts> loaded = await DiscountCatalogLookup.LoadAsync(
            catalog,
            collectedEligible,
            collectedGifts,
            collectedCarton,
            CancellationToken.None);

        Assert.True(loaded.IsSuccess);
        Assert.Equal(1001, loaded.Value.AllProductIds.Count);
        Assert.Equal(1001, loaded.Value.Products.Count);

        Result ownership = DiscountProductOwnership.Validate(
            loaded.Value,
            DiscountCategory.Volume,
            []);
        Result packaging = VolumeCartonPackaging.Validate(loaded.Value);

        Assert.True(ownership.IsSuccess);
        Assert.True(packaging.IsSuccess);
        Assert.Equal(3, catalog.LookupCalls.Count);
        Assert.All(catalog.LookupCalls, batch => Assert.True(batch.Count <= DiscountCatalogLookup.BatchSize));
        Assert.Equal(1001, catalog.RequestedIds.Count);
        Assert.Equal(1001, catalog.RequestedIds.Distinct().Count());
        Assert.Equal(
            loaded.Value.AllProductIds.OrderBy(id => id),
            catalog.RequestedIds.Distinct().OrderBy(id => id));
    }

    [Fact]
    public async Task Separate_requests_do_not_reuse_another_operations_lookup()
    {
        Guid productId = ProductId(1);
        var vendorId = Guid.Parse("11111111-1111-1111-1111-111111111111");
        var catalog = new CountingCatalogApi([Item(productId, vendorId, piecesPerCarton: 12)]);

        Result<DiscountCatalogProducts> first = await DiscountCatalogLookup.LoadAsync(
            catalog,
            [productId],
            [],
            [productId],
            CancellationToken.None);
        Result<DiscountCatalogProducts> second = await DiscountCatalogLookup.LoadAsync(
            catalog,
            [productId],
            [],
            [productId],
            CancellationToken.None);

        Assert.True(first.IsSuccess);
        Assert.True(second.IsSuccess);
        Assert.Equal(2, catalog.LookupCalls.Count);
        Assert.NotSame(first.Value.Products, second.Value.Products);
    }

    [Fact]
    public async Task Incomplete_catalog_lookup_does_not_succeed_validation()
    {
        Guid present = ProductId(1);
        Guid missing = ProductId(2);
        var vendorId = Guid.Parse("11111111-1111-1111-1111-111111111111");
        var catalog = new CountingCatalogApi([Item(present, vendorId, piecesPerCarton: 12)]);

        Result<DiscountCatalogProducts> loaded = await DiscountCatalogLookup.LoadAsync(
            catalog,
            [present, missing],
            [],
            [present, missing],
            CancellationToken.None);

        Assert.True(loaded.IsSuccess);
        Assert.False(loaded.Value.Products.ContainsKey(missing));

        Result ownership = DiscountProductOwnership.Validate(
            loaded.Value,
            DiscountCategory.Volume,
            []);
        Result packaging = VolumeCartonPackaging.Validate(loaded.Value);

        Assert.True(ownership.IsFailure);
        Assert.Equal("Discounts.ProductNotFound", ownership.Error.Code);
        Assert.True(packaging.IsFailure);
        Assert.Equal("Discounts.InvalidCartonPackaging", packaging.Error.Code);
        Assert.Contains(missing.ToString(), packaging.Error.Description, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Carton_packaging_uses_shared_name_and_sku_without_a_second_lookup()
    {
        Guid productId = ProductId(1);
        var vendorId = Guid.Parse("11111111-1111-1111-1111-111111111111");
        var catalog = new CountingCatalogApi(
        [
            Item(productId, vendorId, piecesPerCarton: 0, name: "روغن", sku: "OIL-1")
        ]);

        Result<DiscountCatalogProducts> loaded = await DiscountCatalogLookup.LoadAsync(
            catalog,
            [productId],
            [],
            [productId],
            CancellationToken.None);

        Result packaging = VolumeCartonPackaging.Validate(loaded.Value);

        Assert.True(packaging.IsFailure);
        Assert.Equal("Discounts.InvalidCartonPackaging", packaging.Error.Code);
        Assert.Contains("روغن (OIL-1)", packaging.Error.Description, StringComparison.Ordinal);
        Assert.Single(catalog.LookupCalls);
    }

    private static Guid ProductId(int value) =>
        Guid.Parse($"aaaaaaaa-aaaa-aaaa-aaaa-{value:D12}");

    private static DiscountTierInput CartonTier(int order, IReadOnlyList<Guid> productIds) =>
        new(
            null,
            null,
            "Percent",
            10m,
            null,
            null,
            order,
            MinCartons: "1",
            Products: [.. productIds.Select(id => new DiscountTierProductInput(id))]);

    private static DiscountTierInput UnitTier(
        int order,
        IReadOnlyList<Guid> productIds,
        IReadOnlyList<Guid> giftIds) =>
        new(
            "1",
            null,
            "GiftChoice",
            null,
            null,
            [
                new DiscountTierGiftOptionInput(
                    [.. giftIds.Select(id => new DiscountTierGiftItemInput(id, 1, "Piece"))])
            ],
            order,
            Products: [.. productIds.Select(id => new DiscountTierProductInput(id))]);

    private static CatalogProductLookupItem Item(
        Guid id,
        Guid vendorId,
        int piecesPerCarton,
        string name = "کالا",
        string sku = "SKU") =>
        new(
            id,
            name,
            sku,
            1,
            0,
            1,
            1000m,
            VendorId: vendorId,
            IsActive: true,
            PiecesPerCarton: piecesPerCarton);

    private sealed class CountingCatalogApi(IReadOnlyList<CatalogProductLookupItem> items) : ICatalogQueryApi, ICatalogImportApi
    {
        public List<IReadOnlyCollection<Guid>> LookupCalls { get; } = [];

        public List<Guid> RequestedIds { get; } = [];

        public Task<IReadOnlyList<CatalogProductLookupItem>> LookupProductsAsync(
            IReadOnlyCollection<Guid> productIds,
            CancellationToken cancellationToken = default)
        {
            LookupCalls.Add(productIds);
            RequestedIds.AddRange(productIds);
            return Task.FromResult<IReadOnlyList<CatalogProductLookupItem>>(
            [
                .. items.Where(item => productIds.Contains(item.Id)),
            ]);
        }

        public Task<Result<CatalogProductDiscountFacts>> GetProductDiscountFactsAsync(
            Guid productId,
            Guid customerId,
            Guid storeId,
            Guid userId,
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
        public Task<ImportCatalogProductsResponse> ImportProductsAsync(
            ImportCatalogProductsRequest request,
            CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();
    }
}
