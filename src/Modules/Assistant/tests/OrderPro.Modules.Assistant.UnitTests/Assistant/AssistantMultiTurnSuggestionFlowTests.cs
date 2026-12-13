using System.Text.Json;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Assistant.Application.Abstractions.Catalog;
using OrderPro.Modules.Assistant.Application.Abstractions.Http;
using OrderPro.Modules.Assistant.Application.Abstractions.Ordering;
using OrderPro.Modules.Assistant.Application.Abstractions.Pricing;
using OrderPro.Modules.Assistant.Application.Abstractions.Tools;
using OrderPro.Modules.Assistant.Application.Assistant;
using OrderPro.Modules.Assistant.Domain;
using OrderPro.Modules.Assistant.Domain.Conversations;
using OrderPro.Modules.Assistant.Infrastructure.Tools;

namespace OrderPro.Modules.Assistant.UnitTests.Assistant;

/// <summary>
/// Controlled multi-step path without a live LLM: suggest → strip stock → latest shown → add → outcomes.
/// </summary>
public sealed class AssistantMultiTurnSuggestionFlowTests
{
    private static readonly Guid OilA = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");
    private static readonly Guid OilB = Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb");
    private static readonly Guid OilC = Guid.Parse("cccccccc-cccc-cccc-cccc-cccccccccccc");
    private static readonly Guid OilD = Guid.Parse("dddddddd-dddd-dddd-dddd-dddddddddddd");
    private static readonly Guid SolidMissing = Guid.Parse("eeeeeeee-eeee-eeee-eeee-eeeeeeeeeeee");
    private static readonly Guid Branch = Guid.Parse("ffffffff-ffff-ffff-ffff-ffffffffffff");
    private static readonly Guid CustomerId = Guid.Parse("11111111-1111-1111-1111-111111111111");
    private static readonly Guid StoreId = Guid.Parse("22222222-2222-2222-2222-222222222222");

    [Fact]
    public async Task Suggest_filter_refer_all_add_reports_per_line_without_raw_stock()
    {
        var catalog = new FakeCatalog();
        var pricing = new FakePricing();
        var ordering = new FakeOrdering();
        var http = new FakeHttp(new Dictionary<Guid, decimal>
        {
            [OilA] = 100m,
            [OilB] = 100m,
            [OilC] = 100m,
            [OilD] = 100m,
            [SolidMissing] = 0m
        });
        var scope = new AssistantToolScope(Guid.NewGuid(), CustomerId, StoreId, Guid.NewGuid(), "token");

        using var searchArgs = JsonDocument.Parse("""{"query":"روغن مایع","limit":4}""");
        Result<string> suggested = await AssistantCatalogSuggest.SearchAsync(
            catalog,
            pricing,
            ordering,
            http,
            searchArgs.RootElement,
            scope,
            (_, _, _) => Task.FromResult(Result.Success("{}")),
            searchPages: 1,
            pageSize: 24,
            perGroupLimit: 4,
            relatedStoreMinSample: 3,
            TestContext.Current.CancellationToken);
        Assert.True(suggested.IsSuccess);
        Assert.DoesNotContain("\"available\"", suggested.Value, StringComparison.OrdinalIgnoreCase);

        string projected = ToolResultModelProjection.Compact(
            "search_products",
            searchArgs.RootElement.GetRawText(),
            suggested.Value);
        Assert.DoesNotContain("11127", projected, StringComparison.Ordinal);

        ConversationMessage tool = ConversationMessage.WriteTool(
            Guid.NewGuid(),
            Guid.NewGuid(),
            "call-1",
            "search_products",
            searchArgs.RootElement.GetRawText(),
            suggested.Value,
            DateTime.UtcNow).Value;
        IReadOnlyList<ShownProductEntry> shown = AssistantShownProductList.FromHistory([tool]);
        Guid[] allowed = [.. AssistantShownProductList.AllowedIds(shown)];
        Assert.Equal(4, allowed.Length);
        Assert.DoesNotContain(SolidMissing, allowed);

        var addScope = new AssistantToolScope(
            scope.UserId,
            scope.CustomerId,
            scope.StoreId,
            scope.TurnId,
            scope.Bearer,
            allowed,
            allowed);
        Result<string> added = await AssistantCartPurchase.AddPreparedAsync(
            catalog,
            pricing,
            ordering,
            http,
            allowed.Select(id => (id, 1m, AssistantQuantityUnit.Carton)).ToArray(),
            addScope,
            "idem-all",
            onlyAvailable: true,
            TestContext.Current.CancellationToken);

        Assert.True(added.IsSuccess);
        Assert.Equal(4, ordering.LastLines!.Count);
        Assert.All(ordering.LastLines, line => Assert.Equal(12, line.Quantity));
        Assert.Contains("\"addedQuantity\":12", added.Value, StringComparison.Ordinal);
        Assert.DoesNotContain("\"available\":", added.Value, StringComparison.OrdinalIgnoreCase);
        Assert.True(http.AvailabilityPosts <= 3);
    }

    private sealed class FakeCatalog : IAssistantCatalogClient
    {
        public Task<Result<IReadOnlyList<AssistantProductHit>>> SearchAsync(
            string bearer,
            Guid customerId,
            Guid storeId,
            string query,
            int limit,
            CancellationToken cancellationToken) =>
            Task.FromResult(Result.Success<IReadOnlyList<AssistantProductHit>>(
            [
                new(OilA, "روغن مایع ۱", null, 1000m, true),
                new(OilB, "روغن مایع ۲", null, 1000m, true),
                new(OilC, "روغن مایع ۳", null, 1000m, true),
                new(OilD, "روغن مایع ۴", null, 1000m, true),
                new(SolidMissing, "روغن جامد", null, 1000m, true)
            ]));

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
                    line.ProductId, line.Quantity, Branch, Guid.NewGuid(), null)).ToArray());
    }

    private sealed class FakeOrdering : IAssistantOrderingClient
    {
        public IReadOnlyList<(Guid ProductId, int Quantity)>? LastLines { get; private set; }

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
            bool allowPartialStockFailures = false)
        {
            LastLines = lines;
            string json = JsonSerializer.Serialize(new
            {
                success = true,
                added = lines.Select(line => new { productId = line.ProductId, quantity = line.Quantity }),
                skipped = Array.Empty<object>()
            });
            return Task.FromResult(Result.Success(json));
        }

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

            if (!path.Contains("availability", StringComparison.OrdinalIgnoreCase))
            {
                return Task.FromResult(Result.Success("{}"));
            }

            AvailabilityPosts++;
            using var document = JsonDocument.Parse(string.IsNullOrWhiteSpace(jsonBody) ? "{}" : jsonBody);
            Guid[] ids = document.RootElement.TryGetProperty("productIds", out JsonElement array)
                ? [.. array.EnumerateArray().Select(item => Guid.Parse(item.GetString()!))]
                : [];
            return Task.FromResult(Result.Success(JsonSerializer.Serialize(new
            {
                items = ids.Select(id => new { productId = id, available = stock.GetValueOrDefault(id) })
            })));
        }
    }
}
