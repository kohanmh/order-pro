using System.Text.Json;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Assistant.Application.Abstractions.Catalog;
using OrderPro.Modules.Assistant.Application.Abstractions.Http;
using OrderPro.Modules.Assistant.Application.Abstractions.Ordering;
using OrderPro.Modules.Assistant.Application.Abstractions.Pricing;
using OrderPro.Modules.Assistant.Application.Abstractions.Tools;
using OrderPro.Modules.Assistant.Application.Assistant;
using OrderPro.Modules.Assistant.Infrastructure.Tools;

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
        var pricing = new FakePricing();
        var ordering = new FakeOrdering();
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
            ordering,
            http,
            args.RootElement,
            scope,
            (_, _, _) => Task.FromResult(Result.Success("{}")),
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
        Assert.True(http.AvailabilityPosts <= 3, "availability must stay batched per group, not per item");
        Assert.Equal(0, http.AvailabilityGets);
    }

    [Fact]
    public async Task Expanded_pages_surface_orderable_liquid_oil_beyond_first_page()
    {
        var catalog = new ExpandingCatalog();
        var pricing = new FakePricing();
        var ordering = new FakeOrdering();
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
            ordering,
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

                return Task.FromResult(Result.Success("""{"items":[]}"""));
            },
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

    private sealed class FakeCatalog(Dictionary<string, AssistantProductHit[]> byQuery) : IAssistantCatalogClient
    {
        public Task<Result<IReadOnlyList<AssistantProductHit>>> SearchAsync(
            string bearer,
            Guid customerId,
            Guid storeId,
            string query,
            int limit,
            CancellationToken cancellationToken)
        {
            if (byQuery.TryGetValue(query, out AssistantProductHit[]? hits))
            {
                return Task.FromResult(Result.Success<IReadOnlyList<AssistantProductHit>>(hits.Take(limit).ToArray()));
            }

            return Task.FromResult(Result.Success<IReadOnlyList<AssistantProductHit>>([]));
        }

        public Task<Result<IReadOnlyDictionary<Guid, AssistantProductPackaging>>> GetPackagingAsync(
            string bearer,
            Guid customerId,
            Guid storeId,
            IReadOnlyList<Guid> productIds,
            CancellationToken cancellationToken)
        {
            IReadOnlyDictionary<Guid, AssistantProductPackaging> map = productIds.ToDictionary(
                id => id,
                id => new AssistantProductPackaging(id, id.ToString("D"), 12, 1));
            return Task.FromResult(Result.Success(map));
        }
    }

    /// <summary>First search page is only solid oil; page-2 list supplies liquid oil.</summary>
    private sealed class ExpandingCatalog : IAssistantCatalogClient
    {
        public Task<Result<IReadOnlyList<AssistantProductHit>>> SearchAsync(
            string bearer,
            Guid customerId,
            Guid storeId,
            string query,
            int limit,
            CancellationToken cancellationToken) =>
            Task.FromResult(Result.Success<IReadOnlyList<AssistantProductHit>>(
                [Hit(SolidOil, "روغن جامد")]));

        public Task<Result<IReadOnlyDictionary<Guid, AssistantProductPackaging>>> GetPackagingAsync(
            string bearer,
            Guid customerId,
            Guid storeId,
            IReadOnlyList<Guid> productIds,
            CancellationToken cancellationToken) =>
            Task.FromResult(Result.Success<IReadOnlyDictionary<Guid, AssistantProductPackaging>>(
                productIds.ToDictionary(
                    id => id,
                    id => new AssistantProductPackaging(id, id.ToString("D"), 12, 1))));
    }

    private sealed class FakePricing : IAssistantPricingClient
    {
        public Task<IReadOnlyList<AssistantProductHit>> ApplyOffersAsync(
            string bearer,
            Guid customerId,
            Guid storeId,
            IReadOnlyList<AssistantProductHit> products,
            CancellationToken cancellationToken) =>
            Task.FromResult(products);

        public Task<IReadOnlyList<AssistantResolvedOffer>> ResolveOffersAsync(
            string bearer,
            Guid customerId,
            Guid storeId,
            IReadOnlyList<(Guid ProductId, int Quantity)> lines,
            CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<AssistantResolvedOffer>>(
                lines.Select(line => new AssistantResolvedOffer(
                    line.ProductId,
                    line.Quantity,
                    Branch,
                    Guid.NewGuid(),
                    null)).ToArray());
    }

    private sealed class FakeOrdering : IAssistantOrderingClient
    {
        public Task<Result<string>> GetCartAsync(
            string bearer, Guid customerId, Guid storeId, CancellationToken cancellationToken) =>
            Task.FromResult(Result.Success("""{"items":[]}"""));

        public Task<Result<string>> AddProductsAsync(
            string bearer,
            Guid customerId,
            Guid storeId,
            IReadOnlyList<(Guid ProductId, int Quantity)> lines,
            string idempotencyKey,
            CancellationToken cancellationToken,
            bool allowPartialStockFailures = false) =>
            Task.FromResult(Result.Success("""{"success":true,"added":[]}"""));

        public Task<Result<string>> RemoveFromCartAsync(
            string bearer, Guid customerId, Guid storeId, Guid productId, CancellationToken cancellationToken) =>
            Task.FromResult(Result.Success("{}"));

        public Task<Result<string>> GetRecentOrdersAsync(
            string bearer, Guid customerId, Guid storeId, int limit, CancellationToken cancellationToken) =>
            Task.FromResult(Result.Success("[]"));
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
            if (path.Contains("typical-basket", StringComparison.OrdinalIgnoreCase)
                || path.Contains("neighbourhood-basket", StringComparison.OrdinalIgnoreCase))
            {
                return Task.FromResult(Result.Success("[]"));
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
