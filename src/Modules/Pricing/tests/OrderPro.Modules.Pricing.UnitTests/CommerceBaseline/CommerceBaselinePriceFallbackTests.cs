using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Catalog.PublicApi;
using OrderPro.Modules.Pricing.Application.Quotes.Queries.Shared;

namespace OrderPro.Modules.Pricing.UnitTests.CommerceBaseline;

public sealed class CommerceBaselineAllowedPriceFallbackTests
{
    [Fact]
    public async Task Product_without_a_positive_base_price_does_not_become_a_priced_offer()
    {
        decimal? missing = await BasePriceFallback.TryGetBasePriceAsync(
            new LookupCatalog([]),
            CommerceBaselineFixtures.Product3NoPrice,
            CancellationToken.None);
        decimal? zero = await BasePriceFallback.TryGetBasePriceAsync(
            new LookupCatalog([Lookup(CommerceBaselineFixtures.Product3NoPrice, 0m)]),
            CommerceBaselineFixtures.Product3NoPrice,
            CancellationToken.None);

        Assert.Null(missing);
        Assert.Null(zero);
    }

    [Fact]
    public async Task Positive_catalog_base_price_is_returned_unchanged()
    {
        decimal? price = await BasePriceFallback.TryGetBasePriceAsync(
            new LookupCatalog([Lookup(CommerceBaselineFixtures.Product1, 1000m)]),
            CommerceBaselineFixtures.Product1,
            CancellationToken.None);

        Assert.Equal(1000m, price);
    }

    private static CatalogProductLookupItem Lookup(Guid productId, decimal basePrice) =>
        new(productId, "P", "SKU", 1, 0, 1, basePrice, 10m);

    private sealed class LookupCatalog(IReadOnlyList<CatalogProductLookupItem> items) : ICatalogApi
    {
        public Task<IReadOnlyList<CatalogProductLookupItem>> LookupProductsAsync(
            IReadOnlyCollection<Guid> productIds,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(items);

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
    }
}
