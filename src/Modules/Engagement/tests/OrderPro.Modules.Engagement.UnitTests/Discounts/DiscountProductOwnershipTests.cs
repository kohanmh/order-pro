using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Catalog.PublicApi;
using OrderPro.Modules.Engagement.Application.Discounts.Shared;
using OrderPro.Modules.Engagement.Domain.Discounts;

namespace OrderPro.Modules.Engagement.UnitTests.Discounts;

public sealed class DiscountProductOwnershipTests
{
    [Fact]
    public async Task Combo_rejects_products_from_different_vendors()
    {
        var productA = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");
        var productB = Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb");
        var vendorA = Guid.Parse("11111111-1111-1111-1111-111111111111");
        var vendorB = Guid.Parse("22222222-2222-2222-2222-222222222222");
        var catalog = new FakeCatalogApi(
        [
            Item(productA, "شیر", vendorA),
            Item(productB, "نان", vendorB),
        ]);

        Result result = await DiscountProductOwnership.ValidateAsync(
            catalog,
            DiscountCategory.Combo,
            [productA, productB],
            [],
            CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("Discounts.ComboProductsMustShareVendor", result.Error.Code);
        Assert.Contains("نان", result.Error.Description, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Combo_accepts_products_from_one_vendor_without_explicit_vendor_ids()
    {
        var productA = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");
        var productB = Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb");
        var vendorA = Guid.Parse("11111111-1111-1111-1111-111111111111");
        var catalog = new FakeCatalogApi(
        [
            Item(productA, "شیر", vendorA),
            Item(productB, "ماست", vendorA),
        ]);

        Result result = await DiscountProductOwnership.ValidateAsync(
            catalog,
            DiscountCategory.Combo,
            [productA, productB],
            [],
            CancellationToken.None);

        Assert.True(result.IsSuccess);
    }

    [Fact]
    public async Task Product_scheme_rejects_product_outside_explicit_vendor_target()
    {
        var productId = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");
        var owner = Guid.Parse("11111111-1111-1111-1111-111111111111");
        var target = Guid.Parse("22222222-2222-2222-2222-222222222222");
        var catalog = new FakeCatalogApi([Item(productId, "شیر", owner)]);

        Result result = await DiscountProductOwnership.ValidateAsync(
            catalog,
            DiscountCategory.Product,
            [productId],
            [target],
            CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("Discounts.ProductVendorMismatch", result.Error.Code);
    }

    [Fact]
    public async Task Volume_rejects_products_from_different_vendors()
    {
        var productA = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");
        var productB = Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb");
        var vendorA = Guid.Parse("11111111-1111-1111-1111-111111111111");
        var vendorB = Guid.Parse("22222222-2222-2222-2222-222222222222");
        var catalog = new FakeCatalogApi(
        [
            Item(productA, "شیر", vendorA),
            Item(productB, "نان", vendorB),
        ]);

        Result result = await DiscountProductOwnership.ValidateAsync(
            catalog,
            DiscountCategory.Volume,
            [productA, productB],
            [],
            CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("Discounts.VolumeProductsMustShareVendor", result.Error.Code);
        Assert.Contains("شرکت پخش", result.Error.Description, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Volume_rejects_gift_from_another_vendor()
    {
        var productA = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");
        var gift = Guid.Parse("cccccccc-cccc-cccc-cccc-cccccccccccc");
        var vendorA = Guid.Parse("11111111-1111-1111-1111-111111111111");
        var vendorB = Guid.Parse("22222222-2222-2222-2222-222222222222");
        var catalog = new FakeCatalogApi(
        [
            Item(productA, "شیر", vendorA),
            Item(gift, "هدیه", vendorB),
        ]);

        Result result = await DiscountProductOwnership.ValidateAsync(
            catalog,
            DiscountCategory.Volume,
            [productA],
            [],
            CancellationToken.None,
            [gift]);

        Assert.True(result.IsFailure);
        Assert.Equal("Discounts.VolumeGiftVendorMismatch", result.Error.Code);
    }

    [Fact]
    public async Task Volume_rejects_missing_catalog_product()
    {
        var productA = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");
        var catalog = new FakeCatalogApi([]);

        Result result = await DiscountProductOwnership.ValidateAsync(
            catalog,
            DiscountCategory.Volume,
            [productA],
            [],
            CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("Discounts.ProductNotFound", result.Error.Code);
        Assert.Equal("کالای انتخاب\u200Cشده در سیستم تعریف نشده است.", result.Error.Description);
    }

    [Fact]
    public async Task Product_scheme_does_not_require_vendor_ids_from_product_owners()
    {
        var productId = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");
        var owner = Guid.Parse("11111111-1111-1111-1111-111111111111");
        var catalog = new FakeCatalogApi([Item(productId, "شیر", owner)]);

        Result result = await DiscountProductOwnership.ValidateAsync(
            catalog,
            DiscountCategory.Product,
            [productId],
            [],
            CancellationToken.None);

        Assert.True(result.IsSuccess);
    }

    private static CatalogProductLookupItem Item(Guid id, string name, Guid vendorId) =>
        new(
            id,
            name,
            "SKU",
            1,
            0,
            1,
            1000m,
            VendorId: vendorId,
            IsActive: true);

    private sealed class FakeCatalogApi(IReadOnlyList<CatalogProductLookupItem> items) : ICatalogQueryApi, ICatalogImportApi
    {
        public Task<IReadOnlyList<CatalogProductLookupItem>> LookupProductsAsync(
            IReadOnlyCollection<Guid> productIds,
            CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<CatalogProductLookupItem>>(
            [
                .. items.Where(item => productIds.Contains(item.Id)),
            ]);

        public Task<Result<CatalogProductDiscountFacts>> GetProductDiscountFactsAsync(
            Guid productId,
            Guid customerId,
            Guid storeId,
            Guid userId,
            CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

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
    }
}
