using System.Text.Json;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Assistant.Application.Abstractions.Catalog;
using OrderPro.Modules.Assistant.Application.Abstractions.Http;
using OrderPro.Modules.Assistant.Application.Abstractions.Tools;
using OrderPro.Modules.Assistant.Application.Assistant;
using OrderPro.Modules.Assistant.Application.Tools;
using OrderPro.Modules.Assistant.UnitTests.Fakes;
using OrderPro.Modules.Catalog.PublicApi;

namespace OrderPro.Modules.Assistant.UnitTests.Tools;

public sealed class AssistantCatalogSuggestTests
{
    private static readonly Guid SolidOil = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");
    private static readonly Guid LiquidOil = Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb");
    private static readonly Guid Paste = Guid.Parse("cccccccc-cccc-cccc-cccc-cccccccccccc");
    private static readonly Guid Shampoo = Guid.Parse("dddddddd-dddd-dddd-dddd-dddddddddddd");
    private static readonly Guid Branch = Guid.Parse("eeeeeeee-eeee-eeee-eeee-eeeeeeeeeeee");
    private static readonly Guid CustomerId = Guid.Parse("11111111-1111-1111-1111-111111111111");
    private static readonly Guid StoreId = Guid.Parse("22222222-2222-2222-2222-222222222222");

    [Fact]
    public async Task Multi_group_search_keeps_other_groups_when_one_product_is_unavailable()
    {
        var catalog = new FakeCatalog(new Dictionary<string, AssistantProductHit[]>
        {
            ["رب"] = [Hit(Paste, "رب")],
            ["روغن"] = [Hit(SolidOil, "روغن جامد"), Hit(LiquidOil, "روغن مایع")],
            ["شامپو گیاهی"] = [Hit(Shampoo, "شامپو گیاهی")]
        });
        FakePricingApi pricing = new(defaultBranchId: Branch);
        var ordering = new FakeOrderingCartApi();
        var http = new FakeHttp(new Dictionary<Guid, decimal>
        {
            [Paste] = 100m,
            [SolidOil] = 0m,
            [LiquidOil] = 100m,
            [Shampoo] = 100m
        });
        var scope = new AssistantToolScope(Guid.NewGuid(), CustomerId, StoreId, Guid.NewGuid(), "token");

        using var args = JsonDocument.Parse(
            """{"queries":["رب","روغن","شامپو گیاهی"],"limit":4}""");
        Result<string> result = await AssistantCatalogSuggest.SearchAsync(
            catalog,
            pricing,
            new FakeEngagementApi(),
            new FakeCustomerApi(),
            ordering,
            new FakeOrderingPurchaseHistoryApi(),
            http,
            args.RootElement,
            scope,
            (_, path, _) =>
            {
                // Storefront list path: map searchTerm to FakeCatalog hits.
                string term = ExtractSearchTerm(path);
                IReadOnlyList<AssistantProductHit> hits = catalog.HitsFor(term);
                string json = JsonSerializer.Serialize(new
                {
                    items = hits.Select(hit => new { id = hit.ProductId, name = hit.Name, basePrice = hit.Price })
                });
                return Task.FromResult(Result.Success(json));
            },
            resolveBrand: null,
            searchPages: 2,
            pageSize: 24,
            perGroupLimit: 4,
            relatedStoreMinSample: 3,
            TestContext.Current.CancellationToken);

        Assert.True(result.IsSuccess);
        using var document = JsonDocument.Parse(result.Value);
        Guid[] productIds =
        [
            .. document.RootElement.GetProperty("items").EnumerateArray()
                .Select(item => Guid.Parse(item.GetProperty("productId").GetString()!))
        ];
        Assert.Contains(Paste, productIds);
        Assert.Contains(LiquidOil, productIds);
        Assert.Contains(Shampoo, productIds);
        Assert.DoesNotContain(SolidOil, productIds);
        Assert.DoesNotContain("\"available\"", result.Value, StringComparison.OrdinalIgnoreCase);
        Assert.True(http.AvailabilityPosts >= 1);
        Assert.Equal(1, http.AvailabilityPosts);
        Assert.Equal(0, http.AvailabilityGets);
    }

    [Fact]
    public async Task Three_group_search_prices_and_checks_stock_once()
    {
        var catalog = new FakeCatalog(new Dictionary<string, AssistantProductHit[]>
        {
            ["رب"] = [Hit(Paste, "رب")],
            ["روغن"] = [Hit(SolidOil, "روغن جامد"), Hit(LiquidOil, "روغن مایع")],
            ["شامپو گیاهی"] = [Hit(Shampoo, "شامپو گیاهی")]
        });
        FakePricingApi pricing = new(defaultBranchId: Branch);
        var http = new FakeHttp(new Dictionary<Guid, decimal>
        {
            [Paste] = 100m,
            [SolidOil] = 0m,
            [LiquidOil] = 100m,
            [Shampoo] = 100m
        });
        var scope = new AssistantToolScope(Guid.NewGuid(), CustomerId, StoreId, Guid.NewGuid(), "token");
        int catalogCalls = 0;

        using IDisposable cache = AssistantRequestCache.Enter();
        using var args = JsonDocument.Parse("""{"queries":["رب","روغن","شامپو گیاهی"],"limit":4}""");
        Result<string> result = await AssistantCatalogSuggest.SearchAsync(
            catalog,
            pricing,
            new FakeEngagementApi(),
            new FakeCustomerApi(),
            new FakeOrderingCartApi(),
            new FakeOrderingPurchaseHistoryApi(),
            http,
            args.RootElement,
            scope,
            (_, path, _) =>
            {
                Interlocked.Increment(ref catalogCalls);
                string term = ExtractSearchTerm(path);
                IReadOnlyList<AssistantProductHit> hits = catalog.HitsFor(term);
                string json = JsonSerializer.Serialize(new
                {
                    items = hits.Select(hit => new { id = hit.ProductId, name = hit.Name, basePrice = hit.Price })
                });
                return Task.FromResult(Result.Success(json));
            },
            resolveBrand: null,
            searchPages: 2,
            pageSize: 24,
            perGroupLimit: 4,
            relatedStoreMinSample: 3,
            TestContext.Current.CancellationToken);

        Assert.True(result.IsSuccess);
        Assert.Equal(3, catalogCalls);
        Assert.Equal(3, AssistantRequestCache.Current!.CatalogCalls);
        Assert.True(AssistantRequestCache.Current.CatalogResponseBytes > 0);
        Assert.InRange(catalog.FactsCalls, 1, 2);
        Assert.InRange(pricing.ResolveBatchSizes.Count, 1, 2);
        Assert.Equal(1, http.AvailabilityPosts);
        using var document = JsonDocument.Parse(result.Value);
        Assert.Equal(3, document.RootElement.GetProperty("groups").GetArrayLength());
        Assert.DoesNotContain("available", result.Value, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Expanded_pages_surface_orderable_liquid_oil_beyond_first_page()
    {
        var catalog = new ExpandingCatalog();
        FakePricingApi pricing = new(defaultBranchId: Branch);
        var ordering = new FakeOrderingCartApi();
        var http = new FakeHttp(new Dictionary<Guid, decimal>
        {
            [SolidOil] = 0m,
            [LiquidOil] = 50m
        });
        var scope = new AssistantToolScope(Guid.NewGuid(), CustomerId, StoreId, Guid.NewGuid(), "token");
        int listPages = 0;

        using var args = JsonDocument.Parse("""{"query":"روغن","limit":4}""");
        Result<string> result = await AssistantCatalogSuggest.SearchAsync(
            catalog,
            pricing,
            new FakeEngagementApi(),
            new FakeCustomerApi(),
            ordering,
            new FakeOrderingPurchaseHistoryApi(),
            http,
            args.RootElement,
            scope,
            (_, path, _) =>
            {
                if (path.Contains("page=2", StringComparison.Ordinal))
                {
                    listPages++;
                    string pageJson =
                        "{\"items\":[{\"id\":\"" + LiquidOil.ToString("D") + "\",\"name\":\"روغن مایع\"}]}";
                    return Task.FromResult(Result.Success(pageJson));
                }

                return Task.FromResult(Result.Success(
                    "{\"items\":[{\"id\":\"" + SolidOil.ToString("D") + "\",\"name\":\"روغن جامد\"}]}"));
            },
            resolveBrand: null,
            searchPages: 2,
            pageSize: 1,
            perGroupLimit: 4,
            relatedStoreMinSample: 3,
            TestContext.Current.CancellationToken);

        Assert.True(result.IsSuccess);
        Assert.True(listPages >= 1, "second catalog page must be requested when first page is all unavailable");
        Assert.Contains(LiquidOil.ToString("D"), result.Value, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain(SolidOil.ToString("D"), result.Value, StringComparison.OrdinalIgnoreCase);
    }

    private static AssistantProductHit Hit(Guid id, string name) =>
        new(id, name, null, 1000m, true);

    private static string ExtractSearchTerm(string path)
    {
        const string key = "searchTerm=";
        int start = path.IndexOf(key, StringComparison.OrdinalIgnoreCase);
        if (start < 0)
        {
            return string.Empty;
        }

        start += key.Length;
        int end = path.IndexOf('&', start);
        string encoded = end < 0 ? path[start..] : path[start..end];
        return Uri.UnescapeDataString(encoded);
    }

    private static CatalogProductLookupItem Lookup(AssistantProductHit hit) =>
        new(
            hit.ProductId,
            hit.Name,
            hit.ProductId.ToString("N")[..8],
            1,
            999,
            1,
            hit.Price ?? 0m,
            IsActive: hit.IsActive ?? true,
            PiecesPerCarton: 12);

    private static CatalogProductDiscountFacts Facts(Guid id, string name) =>
        new(id, name, id.ToString("N")[..8], "عدد", 1, 999, 1, 12, 0m, [], null, null);

    private sealed class FakeCatalog(Dictionary<string, AssistantProductHit[]> byQuery) : ICatalogQueryApi, ICatalogImportApi
    {
        public int FactsCalls { get; private set; }

        public AssistantProductHit[] HitsFor(string searchTerm) =>
            byQuery.TryGetValue(searchTerm, out AssistantProductHit[]? hits)
                ? hits
                : [];

        public Task<IReadOnlyList<Guid>> SearchProductIdsAsync(
            string searchTerm,
            CancellationToken cancellationToken = default)
        {
            if (byQuery.TryGetValue(searchTerm, out AssistantProductHit[]? hits))
            {
                return Task.FromResult<IReadOnlyList<Guid>>([.. hits.Select(hit => hit.ProductId)]);
            }

            return Task.FromResult<IReadOnlyList<Guid>>([]);
        }

        public Task<IReadOnlyList<CatalogProductLookupItem>> LookupProductsAsync(
            IReadOnlyCollection<Guid> productIds,
            CancellationToken cancellationToken = default)
        {
            AssistantProductHit[] all = [.. byQuery.Values.SelectMany(hits => hits)];
            return Task.FromResult<IReadOnlyList<CatalogProductLookupItem>>(
                [.. all.Where(hit => productIds.Contains(hit.ProductId)).Select(Lookup)]);
        }

        public Task<Result<IReadOnlyList<CatalogProductDiscountFacts>>> GetProductDiscountFactsManyAsync(
            IReadOnlyList<Guid> productIds,
            Guid customerId,
            Guid storeId,
            Guid userId,
            CancellationToken cancellationToken = default)
        {
            FactsCalls++;
            AssistantProductHit[] all = [.. byQuery.Values.SelectMany(hits => hits)];
            Dictionary<Guid, string> names = all.ToDictionary(hit => hit.ProductId, hit => hit.Name);
            return Task.FromResult(Result.Success<IReadOnlyList<CatalogProductDiscountFacts>>(
                [.. productIds.Select(id => Facts(id, names.GetValueOrDefault(id, id.ToString("D"))))]));
        }

        public Task<Result<CatalogProductDiscountFacts>> GetProductDiscountFactsAsync(
            Guid productId,
            Guid customerId,
            Guid storeId,
            Guid userId,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(Result.Success(Facts(productId, productId.ToString("D"))));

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

    /// <summary>First search page is only solid oil; page-2 list supplies liquid oil.</summary>
    private sealed class ExpandingCatalog : ICatalogQueryApi, ICatalogImportApi
    {
        public Task<IReadOnlyList<Guid>> SearchProductIdsAsync(
            string searchTerm,
            CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<Guid>>([SolidOil]);

        public Task<IReadOnlyList<CatalogProductLookupItem>> LookupProductsAsync(
            IReadOnlyCollection<Guid> productIds,
            CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<CatalogProductLookupItem>>(
                [.. productIds.Select(id => Lookup(Hit(id, id == SolidOil ? "روغن جامد" : id.ToString("D"))))]);

        public Task<Result<IReadOnlyList<CatalogProductDiscountFacts>>> GetProductDiscountFactsManyAsync(
            IReadOnlyList<Guid> productIds,
            Guid customerId,
            Guid storeId,
            Guid userId,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(Result.Success<IReadOnlyList<CatalogProductDiscountFacts>>(
                [.. productIds.Select(id => Facts(id, id.ToString("D")))]));

        public Task<Result<CatalogProductDiscountFacts>> GetProductDiscountFactsAsync(
            Guid productId,
            Guid customerId,
            Guid storeId,
            Guid userId,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(Result.Success(Facts(productId, productId.ToString("D"))));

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


    private sealed class FakeHttp(Dictionary<Guid, decimal> stock) : IAssistantHttpGateway
    {
        public int AvailabilityPosts { get; private set; }
        public int AvailabilityGets { get; private set; }

        public Task<Result<string>> SendAsync(
            string clientName,
            string method,
            string path,
            string bearer,
            string? jsonBody,
            CancellationToken cancellationToken)
        {
            if (path.Contains("typical-basket", StringComparison.OrdinalIgnoreCase))
            {
                return Task.FromResult(Result.Success("[]"));
            }

            if (path.Contains("neighbourhood-basket", StringComparison.OrdinalIgnoreCase))
            {
                return Task.FromResult(Result.Success(
                    """{"independentStoreCount":0,"appliedRadiusKilometers":2,"sampleSufficient":false,"source":"insufficient_geo_sample","items":[]}"""));
            }

            if (path.Contains("availability", StringComparison.OrdinalIgnoreCase))
            {
                if (string.Equals(method, "GET", StringComparison.OrdinalIgnoreCase))
                {
                    AvailabilityGets++;
                }
                else
                {
                    AvailabilityPosts++;
                }

                using var document = JsonDocument.Parse(string.IsNullOrWhiteSpace(jsonBody) ? "{}" : jsonBody);
                Guid[] ids = document.RootElement.TryGetProperty("productIds", out JsonElement array)
                    ? [.. array.EnumerateArray().Select(item => Guid.Parse(item.GetString()!))]
                    : [];
                var items = ids.Select(id => new
                {
                    productId = id,
                    available = stock.GetValueOrDefault(id)
                });
                return Task.FromResult(Result.Success(JsonSerializer.Serialize(new { items })));
            }

            return Task.FromResult(Result.Success("{}"));
        }
    }
}
