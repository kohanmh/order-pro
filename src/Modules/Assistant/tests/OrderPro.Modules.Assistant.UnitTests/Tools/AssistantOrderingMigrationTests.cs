using System.Text.Json;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Assistant.Application.Abstractions.Http;
using OrderPro.Modules.Assistant.Application.Abstractions.Tools;
using OrderPro.Modules.Assistant.Application.Ordering;
using OrderPro.Modules.Assistant.Application.Tools;
using OrderPro.Modules.Assistant.Domain;
using OrderPro.Modules.Assistant.Infrastructure.Http;
using OrderPro.Modules.Assistant.UnitTests.Fakes;
using OrderPro.Modules.Catalog.PublicApi;
using OrderPro.Modules.Ordering.PublicApi;

namespace OrderPro.Modules.Assistant.UnitTests.Tools;

public sealed class AssistantOrderingMigrationTests
{
    [Fact]
    public void Assistant_sources_no_longer_call_ordering_over_http()
    {
        string catalog = ReadSource("Tools", "AssistantCatalogSuggest.cs");
        string registry = ReadSource("Tools", "AssistantToolRegistry.cs");

        Assert.DoesNotContain("Assistant.Ordering", catalog);
        Assert.DoesNotContain("Assistant.Ordering", registry);
        Assert.Contains("GetTypicalBasketAsync", catalog);
        Assert.Contains("GetNeighbourhoodBasketAsync", catalog);
    }

    [Fact]
    public async Task Suggestion_continues_when_purchase_history_fails()
    {
        var productId = Guid.Parse("cccccccc-cccc-cccc-cccc-cccccccccccc");
        var branch = Guid.Parse("eeeeeeee-eeee-eeee-eeee-eeeeeeeeeeee");
        var catalog = new SingleHitCatalog(productId, "رب");
        var history = new FakeOrderingPurchaseHistoryApi(
            Result.Failure<IReadOnlyList<OrderingTypicalBasketLine>>(AssistantErrors.DependencyUnavailable),
            Result.Failure<OrderingNeighbourhoodBasket>(AssistantErrors.DependencyUnavailable));
        var scope = new AssistantToolScope(
            Guid.NewGuid(),
            Guid.Parse("11111111-1111-1111-1111-111111111111"),
            Guid.Parse("22222222-2222-2222-2222-222222222222"),
            Guid.NewGuid(),
            "token");

        using var args = JsonDocument.Parse("""{"query":"رب","limit":4}""");
        Result<string> result = await AssistantCatalogSuggest.SearchAsync(
            catalog,
            new FakePricingApi(defaultBranchId: branch),
            new FakeEngagementApi(),
            new FakeCustomerApi(),
            new FakeOrderingCartApi(),
            history,
            new StockHttp(productId),
            args.RootElement,
            scope,
            (_, _, _) => Task.FromResult(Result.Success(
                "{\"items\":[{\"id\":\"" + productId.ToString("D") + "\",\"name\":\"رب\"}]}")),
            resolveBrand: null,
            searchPages: 1,
            pageSize: 24,
            perGroupLimit: 4,
            relatedStoreMinSample: 3,
            TestContext.Current.CancellationToken);

        Assert.True(result.IsSuccess);
        Assert.Contains(productId.ToString("D"), result.Value, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(1, history.TypicalCalls);
        Assert.Equal(1, history.NeighbourhoodCalls);
    }

    [Fact]
    public async Task Purchase_history_cache_reuses_a_successful_read()
    {
        var inner = new FakeOrderingPurchaseHistoryApi();
        var cache = new AssistantPurchaseHistoryCache(inner);
        var actor = Guid.NewGuid();
        var customer = Guid.NewGuid();
        var store = Guid.NewGuid();

        await cache.GetTypicalBasketAsync(actor, customer, store, null, TestContext.Current.CancellationToken);
        await cache.GetTypicalBasketAsync(actor, customer, store, null, TestContext.Current.CancellationToken);
        await cache.GetNeighbourhoodBasketAsync(actor, customer, store, TestContext.Current.CancellationToken);
        await cache.GetNeighbourhoodBasketAsync(actor, customer, store, TestContext.Current.CancellationToken);

        Assert.Equal(1, inner.TypicalCalls);
        Assert.Equal(1, inner.NeighbourhoodCalls);
    }

    [Fact]
    public async Task Gateway_returns_failure_when_client_has_no_base_address()
    {
        var gateway = new HttpAssistantGateway(new MissingBaseAddressFactory(), Microsoft.Extensions.Logging.Abstractions.NullLogger<HttpAssistantGateway>.Instance);
        Result<string> result = await gateway.SendAsync(
            "Assistant.Ordering",
            "GET",
            "v1/orders/typical-basket",
            "token",
            null,
            TestContext.Current.CancellationToken);

        Assert.True(result.IsFailure);
        Assert.Equal(AssistantErrors.DependencyUnavailable.Code, result.Error.Code);
    }

    private static string ReadSource(string folder, string fileName)
    {
        DirectoryInfo? dir = new(AppContext.BaseDirectory);
        while (dir is not null)
        {
            string candidate = Path.Combine(
                dir.FullName,
                "src",
                "Modules",
                "Assistant",
                "src",
                "OrderPro.Modules.Assistant.Application",
                folder,
                fileName);
            if (File.Exists(candidate))
            {
                return File.ReadAllText(candidate);
            }

            dir = dir.Parent;
        }

        throw new InvalidOperationException(fileName + " not found.");
    }

    private sealed class MissingBaseAddressFactory : IHttpClientFactory
    {
        public HttpClient CreateClient(string name) => new();
    }

    private sealed class StockHttp(Guid productId) : IAssistantHttpGateway
    {
        public Task<Result<string>> SendAsync(
            string clientName,
            string method,
            string path,
            string bearer,
            string? jsonBody,
            CancellationToken cancellationToken)
        {
            string json = JsonSerializer.Serialize(new
            {
                items = new[] { new { productId, available = 10m } }
            });
            return Task.FromResult(Result.Success(json));
        }
    }

    private sealed class SingleHitCatalog(Guid productId, string name) : ICatalogQueryApi, ICatalogImportApi
    {
        public Task<Result<CatalogProductDiscountFacts>> GetProductDiscountFactsAsync(
            Guid productId,
            Guid customerId,
            Guid storeId,
            Guid userId,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(Result.Success(new CatalogProductDiscountFacts(
                productId,
                name,
                productId.ToString("N")[..8],
                "عدد",
                1,
                999,
                1,
                12,
                0m,
                [],
                null,
                null)));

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
            CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<CatalogProductLookupItem>>(
                productIds.Contains(productId)
                    ? [new CatalogProductLookupItem(productId, name, "sku", 1, 999, 1, 1000m, PiecesPerCarton: 12)]
                    : []);
    }
}
