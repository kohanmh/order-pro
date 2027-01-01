using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Assistant.Application.Abstractions.Catalog;
using OrderPro.Modules.Assistant.Application.Pricing;
using OrderPro.Modules.Assistant.UnitTests.Fakes;
using OrderPro.Modules.Catalog.PublicApi;
using OrderPro.Modules.Engagement.PublicApi;

namespace OrderPro.Modules.Assistant.UnitTests.Tools;

public sealed class AssistantConfirmedPricingTests
{
    private static readonly Guid OilId = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");
    private static readonly Guid CustomerId = Guid.Parse("11111111-1111-1111-1111-111111111111");
    private static readonly Guid StoreId = Guid.Parse("22222222-2222-2222-2222-222222222222");

    [Fact]
    public async Task ApplyAsync_confirms_engagement_discount_for_requested_quantity()
    {
        var engagement = new FakeEngagementApi
        {
            PreviewFor = item => item.Quantity >= 12
                ? new EngagementPricePreviewResult(OilId, true, FinalUnitPrice: 180_000m, DiscountPercent: 10m)
                : new EngagementPricePreviewResult(OilId, false, FinalUnitPrice: item.UnitPrice, DiscountPercent: 0m)
        };
        var catalog = new FactsCatalog(taxPercent: 0m, piecesPerCarton: 12);
        AssistantProductHit[] priced =
        [
            new(OilId, "روغن", null, 200_000m, true, DiscountPotential: true)
        ];

        AssistantConfirmedPricing.ApplyResult one = await AssistantConfirmedPricing.ApplyAsync(
            engagement,
            new FakeCustomerApi(),
            catalog,
            CustomerId,
            StoreId,
            Guid.NewGuid(),
            priced,
            new Dictionary<Guid, int> { [OilId] = 1 },
            TestContext.Current.CancellationToken);

        AssistantConfirmedPricing.ApplyResult carton = await AssistantConfirmedPricing.ApplyAsync(
            engagement,
            new FakeCustomerApi(),
            catalog,
            CustomerId,
            StoreId,
            Guid.NewGuid(),
            priced,
            new Dictionary<Guid, int> { [OilId] = 12 },
            TestContext.Current.CancellationToken);

        Assert.False(one.Hits[0].DiscountConfirmed);
        Assert.Null(one.Hits[0].DiscountPercent);
        Assert.Equal(200_000m, one.Hits[0].FinalUnitPrice ?? one.Hits[0].Price);

        Assert.True(carton.Hits[0].DiscountConfirmed);
        Assert.Equal(10m, carton.Hits[0].DiscountPercent);
        Assert.Equal(12, carton.Hits[0].PricedQuantity);
        Assert.True(carton.Hits[0].DiscountAmount is > 0);
        Assert.Equal(1, carton.EngagementCalls);
    }

    [Fact]
    public async Task ApplyAsync_never_treats_margin_as_discount()
    {
        var engagement = new FakeEngagementApi
        {
            PreviewFor = _ => new EngagementPricePreviewResult(
                OilId,
                HasDiscount: false,
                FinalUnitPrice: 200_000m,
                DiscountPercent: 0m,
                MaxMarginPercent: 18m)
        };
        var catalog = new FactsCatalog(taxPercent: 0m, piecesPerCarton: 12);
        AssistantProductHit[] priced = [new(OilId, "روغن", null, 200_000m, true)];

        AssistantConfirmedPricing.ApplyResult result = await AssistantConfirmedPricing.ApplyAsync(
            engagement,
            new FakeCustomerApi(),
            catalog,
            CustomerId,
            StoreId,
            Guid.NewGuid(),
            priced,
            new Dictionary<Guid, int> { [OilId] = 1 },
            TestContext.Current.CancellationToken);

        Assert.False(result.Hits[0].DiscountConfirmed);
        Assert.Null(result.Hits[0].DiscountPercent);
    }

    [Fact]
    public async Task ApplyAsync_keeps_zero_price_with_full_discount()
    {
        var engagement = new FakeEngagementApi
        {
            PreviewFor = _ => new EngagementPricePreviewResult(
                OilId,
                HasDiscount: true,
                FinalUnitPrice: 0m,
                DiscountPercent: 100m)
        };
        var catalog = new FactsCatalog(taxPercent: 0m, piecesPerCarton: 1);
        AssistantProductHit[] priced = [new(OilId, "نمونه", null, 50_000m, true)];

        AssistantConfirmedPricing.ApplyResult result = await AssistantConfirmedPricing.ApplyAsync(
            engagement,
            new FakeCustomerApi(),
            catalog,
            CustomerId,
            StoreId,
            Guid.NewGuid(),
            priced,
            new Dictionary<Guid, int> { [OilId] = 1 },
            TestContext.Current.CancellationToken);

        Assert.True(result.Hits[0].DiscountConfirmed);
        Assert.Equal(100m, result.Hits[0].DiscountPercent);
        Assert.Equal(0m, result.Hits[0].FinalUnitPrice);
        Assert.Equal(0m, result.Hits[0].FinalAmount);
    }

    [Theory]
    [InlineData(1, 1000)]
    [InlineData(1000, 999_900)]
    public async Task ApplyAsync_reports_checkout_payable_for_tax_inclusive_1000(int quantity, long payable)
    {
        var engagement = new FakeEngagementApi();
        var catalog = new FactsCatalog(taxPercent: 10m, piecesPerCarton: 1);
        AssistantProductHit[] priced = [new(OilId, "نمونه", null, 1000m, true, TaxPercent: 10m)];

        AssistantConfirmedPricing.ApplyResult result = await AssistantConfirmedPricing.ApplyAsync(
            engagement,
            new FakeCustomerApi(),
            catalog,
            CustomerId,
            StoreId,
            Guid.NewGuid(),
            priced,
            new Dictionary<Guid, int> { [OilId] = quantity },
            TestContext.Current.CancellationToken);

        Assert.Equal(909m, result.Hits[0].BasePrice);
        Assert.Equal(payable, result.Hits[0].FinalAmount);
        Assert.Equal(0m, result.Hits[0].DiscountAmount);
        Assert.Equal(quantity == 1 ? 91m : 90_900m, result.Hits[0].TaxAmount);
    }

    private sealed class FactsCatalog(decimal taxPercent, int piecesPerCarton) : ICatalogQueryApi, ICatalogImportApi
    {
        public Task<IReadOnlyList<Guid>> SearchProductIdsAsync(
            string searchTerm,
            CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<Guid>>([]);

        public Task<IReadOnlyList<CatalogProductLookupItem>> LookupProductsAsync(
            IReadOnlyCollection<Guid> productIds,
            CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<CatalogProductLookupItem>>([]);

        public Task<Result<IReadOnlyList<CatalogProductDiscountFacts>>> GetProductDiscountFactsManyAsync(
            IReadOnlyList<Guid> productIds,
            Guid customerId,
            Guid storeId,
            Guid userId,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(Result.Success<IReadOnlyList<CatalogProductDiscountFacts>>(
            [
                .. productIds.Select(id => new CatalogProductDiscountFacts(
                    id,
                    "روغن",
                    "SKU",
                    "عدد",
                    1,
                    int.MaxValue,
                    1,
                    piecesPerCarton,
                    taxPercent,
                    [],
                    null,
                    null))
            ]));

        public Task<Result<CatalogProductDiscountFacts>> GetProductDiscountFactsAsync(
            Guid productId,
            Guid customerId,
            Guid storeId,
            Guid userId,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(Result.Success(new CatalogProductDiscountFacts(
                productId,
                "روغن",
                "SKU",
                "عدد",
                1,
                int.MaxValue,
                1,
                piecesPerCarton,
                taxPercent,
                [],
                null,
                null)));




    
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
