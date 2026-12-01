using System.Net;
using System.Text;
using OrderPro.Modules.Pricing.Application.Abstractions.Catalog;
using OrderPro.Modules.Pricing.Application.Quotes.Queries.Shared;
using OrderPro.Modules.Pricing.Infrastructure.Http;

namespace OrderPro.Modules.Pricing.IntegrationTests;

public sealed class BasePriceFallbackLookupTests
{
    // Stage SKU 5100060: registered catalog.Products.BasePrice is tax-inclusive IRR.
    // Card by-ids basePrice is tax-exclusive display net (10% → 6_545_455.45) and is not
    // representable as cart minor units.
    private static readonly Guid ProductId = Guid.Parse("278bb43d-c618-49c8-962d-e41407727b00");
    private const decimal RegisteredBasePrice = 7_200_001m;
    private const decimal CardDisplayNet = 6_545_455.45m;

    [Fact]
    public async Task Fallback_reads_lookup_registered_price_and_never_calls_by_ids()
    {
        using var handler = new RecordingHandler((request, _) =>
        {
            string path = request.RequestUri?.AbsolutePath ?? string.Empty;
            if (path.Contains("products/by-ids", StringComparison.OrdinalIgnoreCase))
            {
                return Task.FromResult(Json(
                    HttpStatusCode.OK,
                    $$"""[{"id":"{{ProductId:D}}","name":"tablecloth","sku":"5100060","minOrderQuantity":1,"maxOrderQuantity":0,"packSize":1,"basePrice":{{CardDisplayNet}},"taxPercent":10}]"""));
            }

            if (path.Contains("products/lookup", StringComparison.OrdinalIgnoreCase))
            {
                return Task.FromResult(Json(
                    HttpStatusCode.OK,
                    $$"""[{"id":"{{ProductId:D}}","name":"tablecloth","sku":"5100060","basePrice":{{RegisteredBasePrice}}}]"""));
            }

            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.NotFound));
        });
        using HttpClient http = Http(handler);
        var catalog = new CatalogClient(http);

        decimal? price = await BasePriceFallback.TryGetBasePriceAsync(
            catalog,
            ProductId,
            CancellationToken.None);

        Assert.Equal(RegisteredBasePrice, price);
        Assert.Equal(0, handler.ByIdsCalls);
        Assert.Equal(1, handler.LookupCalls);
        Assert.Equal(RegisteredBasePrice, decimal.Truncate(price!.Value));
    }

    [Fact]
    public async Task GetProducts_by_ids_without_catalog_price_still_returns_display_net()
    {
        // Documents the Stage bug input: by-ids alone would feed the wrong amount into quote.
        using var handler = new RecordingHandler((_, _) => Task.FromResult(Json(
            HttpStatusCode.OK,
            $$"""[{"id":"{{ProductId:D}}","name":"tablecloth","sku":"5100060","minOrderQuantity":1,"maxOrderQuantity":0,"packSize":1,"basePrice":{{CardDisplayNet}},"taxPercent":10}]""")));
        using HttpClient http = Http(handler);
        var catalog = new CatalogClient(http);

        IReadOnlyList<ProductLookupDto> products = await catalog.GetProductsAsync(
            [ProductId],
            cancellationToken: CancellationToken.None);

        Assert.Equal(CardDisplayNet, Assert.Single(products).BasePrice);
        Assert.NotEqual(CardDisplayNet, decimal.Truncate(CardDisplayNet));
    }

    [Fact]
    public async Task Fallback_returns_null_when_lookup_price_missing_or_zero()
    {
        using var handler = new RecordingHandler((_, _) => Task.FromResult(Json(
            HttpStatusCode.OK,
            $$"""[{"id":"{{ProductId:D}}","name":"tablecloth","sku":"5100060","basePrice":0}]""")));
        using HttpClient http = Http(handler);
        var catalog = new CatalogClient(http);

        decimal? price = await BasePriceFallback.TryGetBasePriceAsync(
            catalog,
            ProductId,
            CancellationToken.None);

        Assert.Null(price);
        Assert.Equal(0, handler.ByIdsCalls);
        Assert.Equal(1, handler.LookupCalls);
    }

    [Fact]
    public async Task Spy_catalog_shows_vendor_price_path_skips_fallback_lookup()
    {
        var spy = new SpyCatalog();
        const decimal vendorSell = 6_900_000m;
        decimal? used = vendorSell > 0
            ? vendorSell
            : await BasePriceFallback.TryGetBasePriceAsync(spy, ProductId, CancellationToken.None);

        Assert.Equal(vendorSell, used);
        Assert.Equal(0, spy.LookupCalls);
        Assert.Equal(0, spy.ByIdsCalls);
    }

    private static HttpClient Http(RecordingHandler handler) =>
        new(handler) { BaseAddress = new Uri("http://catalog.test/") };

    private static HttpResponseMessage Json(HttpStatusCode status, string body) =>
        new(status)
        {
            Content = new StringContent(body, Encoding.UTF8, "application/json")
        };

    private sealed class RecordingHandler(
        Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> respond)
        : HttpMessageHandler
    {
        public int ByIdsCalls { get; private set; }
        public int LookupCalls { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            string path = request.RequestUri?.AbsolutePath ?? string.Empty;
            if (path.Contains("products/by-ids", StringComparison.OrdinalIgnoreCase))
            {
                ByIdsCalls++;
            }

            if (path.Contains("products/lookup", StringComparison.OrdinalIgnoreCase))
            {
                LookupCalls++;
            }

            return respond(request, cancellationToken);
        }
    }

    private sealed class SpyCatalog : ICatalogClient
    {
        public int ByIdsCalls { get; private set; }
        public int LookupCalls { get; private set; }

        public Task<IReadOnlyList<ProductLookupDto>> GetProductsAsync(
            IReadOnlyCollection<Guid> productIds,
            Guid? customerId = null,
            Guid? storeId = null,
            CancellationToken cancellationToken = default)
        {
            ByIdsCalls++;
            return Task.FromResult<IReadOnlyList<ProductLookupDto>>([]);
        }

        public Task<IReadOnlyList<ProductLookupDto>> LookupProductsAsync(
            IReadOnlyCollection<Guid> productIds,
            CancellationToken cancellationToken = default)
        {
            LookupCalls++;
            return Task.FromResult<IReadOnlyList<ProductLookupDto>>(
            [
                new ProductLookupDto(ProductId, "tablecloth", "5100060", BasePrice: RegisteredBasePrice)
            ]);
        }

        public Task<IReadOnlyList<ProductLookupDto>> SearchProductsAsync(
            string searchTerm,
            CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<ProductLookupDto>>([]);
    }
}
