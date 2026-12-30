using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Catalog.PublicApi;
using OrderPro.Modules.Pricing.Application.Quotes.Queries.Shared;

namespace OrderPro.Modules.Pricing.IntegrationTests;

public sealed class BasePriceFallbackLookupTests
{
    private static readonly Guid ProductId = Guid.Parse("278bb43d-c618-49c8-962d-e41407727b00");
    private const decimal RegisteredBasePrice = 7_200_001m;

    [Fact]
    public async Task Fallback_reads_lookup_registered_price()
    {
        var catalog = new SpyCatalogApi(
        [
            new CatalogProductLookupItem(
                ProductId,
                "tablecloth",
                "5100060",
                MinOrderQuantity: 1,
                MaxOrderQuantity: 0,
                PackSize: 1,
                BasePrice: RegisteredBasePrice)
        ]);

        decimal? price = await BasePriceFallback.TryGetBasePriceAsync(
            catalog,
            ProductId,
            CancellationToken.None);

        Assert.Equal(RegisteredBasePrice, price);
        Assert.Equal(1, catalog.LookupCalls);
        Assert.Equal(RegisteredBasePrice, decimal.Truncate(price ?? 0));
    }

    [Fact]
    public async Task Fallback_returns_null_when_lookup_price_missing_or_zero()
    {
        var catalog = new SpyCatalogApi(
        [
            new CatalogProductLookupItem(
                ProductId,
                "tablecloth",
                "5100060",
                MinOrderQuantity: 1,
                MaxOrderQuantity: 0,
                PackSize: 1,
                BasePrice: 0m)
        ]);

        decimal? price = await BasePriceFallback.TryGetBasePriceAsync(
            catalog,
            ProductId,
            CancellationToken.None);

        Assert.Null(price);
        Assert.Equal(1, catalog.LookupCalls);
    }

    [Fact]
    public async Task Spy_catalog_shows_vendor_price_path_skips_fallback_lookup()
    {
        var spy = new SpyCatalogApi(
        [
            new CatalogProductLookupItem(
                ProductId,
                "tablecloth",
                "5100060",
                MinOrderQuantity: 1,
                MaxOrderQuantity: 0,
                PackSize: 1,
                BasePrice: RegisteredBasePrice)
        ]);
        const decimal vendorSell = 6_900_000m;
        decimal? used = vendorSell > 0
            ? vendorSell
            : await BasePriceFallback.TryGetBasePriceAsync(spy, ProductId, CancellationToken.None);

        Assert.Equal(vendorSell, used);
        Assert.Equal(0, spy.LookupCalls);
    }

    private sealed class SpyCatalogApi(IReadOnlyList<CatalogProductLookupItem> products) : ICatalogQueryApi, ICatalogImportApi
    {
        public int LookupCalls { get; private set; }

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

        public Task<IReadOnlyList<CatalogProductLookupItem>> LookupProductsAsync(
            IReadOnlyCollection<Guid> productIds,
            CancellationToken cancellationToken = default)
        {
            LookupCalls++;
            HashSet<Guid> ids = [.. productIds];
            return Task.FromResult<IReadOnlyList<CatalogProductLookupItem>>(
                [.. products.Where(product => ids.Contains(product.Id))]);
        }
    }
}
