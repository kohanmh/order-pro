using System.Text.Json;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Assistant.Application.Abstractions.Catalog;
using OrderPro.Modules.Assistant.Application.Abstractions.Http;
using OrderPro.Modules.Assistant.Application.Abstractions.Ordering;
using OrderPro.Modules.Assistant.Application.Abstractions.Pricing;
using OrderPro.Modules.Assistant.Application.Abstractions.Tools;
using OrderPro.Modules.Assistant.Application.Assistant;
using OrderPro.Modules.Assistant.Domain;
using OrderPro.Modules.Assistant.Infrastructure.Catalog;
using OrderPro.Modules.Assistant.Infrastructure.Json;

namespace OrderPro.Modules.Assistant.Infrastructure.Tools;

/// <summary>
/// Purchasable, ranked catalog suggestions for the assistant search path.
/// </summary>
internal static class AssistantCatalogSuggest
{
    internal sealed record SuggestedItem(
        Guid ProductId,
        string Name,
        string? Brand,
        decimal? Price,
        string? Currency,
        Guid? VendorProductId,
        string? SkipReason,
        decimal? DiscountPercent,
        string Group,
        string SuggestionReason,
        string OrderabilityStatus,
        bool Orderable,
        string? SubstituteKind = null);

    internal static async Task<Result<string>> SearchAsync(
        IAssistantCatalogClient catalog,
        IAssistantPricingClient pricing,
        IAssistantOrderingClient ordering,
        IAssistantHttpGateway http,
        JsonElement root,
        AssistantToolScope scope,
        Func<string, string, string, Task<Result<string>>> getCatalog,
        int searchPages,
        int pageSize,
        int perGroupLimit,
        int relatedStoreMinSample,
        CancellationToken cancellationToken)
    {
        string brand = ReadString(root, "brand");
        string category = ReadString(root, "category_slug");
        bool preferDiscount = ReadBool(root, "prefer_discount")
            || ReadBool(root, "preferDiscount")
            || ReadBool(root, "on_promotion_only")
            || ReadBool(root, "onPromotionOnly");
        AssistantSuggestionIntent intent = preferDiscount
            ? AssistantSuggestionIntent.PreferDiscount
            : AssistantSuggestionIntent.General;

        IReadOnlyList<string> groups = AssistantQueryGroups.Split(
            ReadString(root, "query"),
            ReadStringList(root, "queries"));
        if (groups.Count == 0 && string.IsNullOrWhiteSpace(brand) && string.IsNullOrWhiteSpace(category))
        {
            return Result.Failure<string>(AssistantErrors.Invalid);
        }

        if (groups.Count == 0)
        {
            groups = [string.IsNullOrWhiteSpace(category) ? brand : category];
        }

        int pages = Math.Clamp(searchPages, 1, 5);
        int size = Math.Clamp(pageSize, 1, 48);
        int limit = Math.Clamp(
            ReadInt(root, "limit", perGroupLimit),
            1,
            Math.Max(perGroupLimit, 12));

        AssistantRankSignals signals = await LoadRankSignalsAsync(
            http,
            scope,
            relatedStoreMinSample,
            cancellationToken);

        var items = new List<SuggestedItem>();
        var groupSummaries = new List<object>();
        int pricingCalls = 0;
        int availabilityPosts = 0;

        foreach (string group in groups)
        {
            Result<(IReadOnlyList<SuggestedItem> Items, int PricingCalls, int AvailabilityPosts)> groupResult =
                await SearchGroupAsync(
                    catalog,
                    pricing,
                    ordering,
                    http,
                    scope,
                    getCatalog,
                    group,
                    brand,
                    category,
                    intent,
                    signals,
                    pages,
                    size,
                    limit,
                    cancellationToken);
            if (groupResult.IsFailure)
            {
                groupSummaries.Add(new
                {
                    group,
                    status = "failed",
                    reason = groupResult.Error.Code,
                    itemCount = 0
                });
                continue;
            }

            pricingCalls += groupResult.Value.PricingCalls;
            availabilityPosts += groupResult.Value.AvailabilityPosts;
            items.AddRange(groupResult.Value.Items);
            groupSummaries.Add(new
            {
                group,
                status = groupResult.Value.Items.Count > 0 ? "ok" : "empty",
                itemCount = groupResult.Value.Items.Count
            });
        }

        return JsonSerializer.Serialize(new
        {
            success = true,
            intent = intent == AssistantSuggestionIntent.PreferDiscount ? "prefer_discount" : "general",
            groups = groupSummaries,
            items,
            diagnostics = new
            {
                pricingCalls,
                availabilityBatchPosts = availabilityPosts,
                relatedStoreSampleSufficient = signals.RelatedStoreSampleSufficient
            }
        }, AssistantJson.Web);
    }

    private static async Task<Result<(IReadOnlyList<SuggestedItem> Items, int PricingCalls, int AvailabilityPosts)>> SearchGroupAsync(
        IAssistantCatalogClient catalog,
        IAssistantPricingClient pricing,
        IAssistantOrderingClient ordering,
        IAssistantHttpGateway http,
        AssistantToolScope scope,
        Func<string, string, string, Task<Result<string>>> getCatalog,
        string group,
        string brand,
        string category,
        AssistantSuggestionIntent intent,
        AssistantRankSignals signals,
        int pages,
        int pageSize,
        int limit,
        CancellationToken cancellationToken)
    {
        List<AssistantProductHit> candidates = [];
        HashSet<Guid> seen = [];
        for (int page = 1; page <= pages; page++)
        {
            Result<IReadOnlyList<AssistantProductHit>> pageHits = await FetchCandidatesAsync(
                catalog,
                getCatalog,
                scope,
                group,
                brand,
                category,
                page,
                pageSize,
                cancellationToken);
            if (pageHits.IsFailure)
            {
                if (candidates.Count == 0)
                {
                    return Result.Failure<(IReadOnlyList<SuggestedItem>, int, int)>(pageHits.Error);
                }

                break;
            }

            int addedThisPage = 0;
            foreach (AssistantProductHit hit in pageHits.Value)
            {
                if (seen.Add(hit.ProductId))
                {
                    candidates.Add(hit);
                    addedThisPage++;
                }
            }

            // Keep paging while the catalog still returns a full page of new candidates.
            if (pageHits.Value.Count < pageSize || addedThisPage == 0)
            {
                break;
            }
        }

        if (candidates.Count == 0)
        {
            return (Array.Empty<SuggestedItem>(), 0, 0);
        }

        IReadOnlyList<AssistantProductHit> priced = await pricing.ApplyOffersAsync(
            scope.Bearer,
            scope.CustomerId,
            scope.StoreId,
            candidates,
            cancellationToken);

        Result<IReadOnlyDictionary<Guid, AssistantProductPackaging>> packaging = await catalog.GetPackagingAsync(
            scope.Bearer,
            scope.CustomerId,
            scope.StoreId,
            [.. priced.Select(item => item.ProductId)],
            cancellationToken);

        var requests = new List<(Guid ProductId, decimal Amount, AssistantQuantityUnit Unit)>();
        foreach (AssistantProductHit hit in priced)
        {
            if (!string.IsNullOrWhiteSpace(hit.SkipReason))
            {
                continue;
            }

            int minQty = 1;
            if (packaging is { IsSuccess: true }
                && packaging.Value.TryGetValue(hit.ProductId, out AssistantProductPackaging? pack)
                && pack.PackSize > 1)
            {
                minQty = pack.PackSize;
            }

            requests.Add((hit.ProductId, minQty, AssistantQuantityUnit.Piece));
        }

        IReadOnlyDictionary<Guid, (bool? Orderable, string Status)> orderability =
            await AssistantCartPurchase.EvaluateOrderabilityAsync(
                catalog,
                pricing,
                ordering,
                http,
                scope,
                requests,
                cancellationToken);

        var orderableHits = new List<AssistantProductHit>();
        foreach (AssistantProductHit hit in priced)
        {
            if (!orderability.TryGetValue(hit.ProductId, out (bool? Orderable, string Status) decision))
            {
                continue;
            }

            if (decision.Orderable == true)
            {
                orderableHits.Add(hit);
            }
        }

        IReadOnlyList<(AssistantRankCandidate Candidate, string Reason)> ranked = AssistantSuggestionRanker.Rank(
            orderableHits.Select(hit => new AssistantRankCandidate(
                hit.ProductId,
                group,
                hit.Name,
                hit.Brand,
                hit.DiscountPercent,
                ConditionsMet: string.IsNullOrWhiteSpace(hit.SkipReason) && hit.DiscountPercent is > 0,
                PreferDiscountIntent: intent == AssistantSuggestionIntent.PreferDiscount)),
            intent,
            signals);

        SuggestedItem[] items =
        [
            .. ranked.Take(limit).Select(entry =>
            {
                AssistantProductHit hit = orderableHits.First(item => item.ProductId == entry.Candidate.ProductId);
                return new SuggestedItem(
                    hit.ProductId,
                    hit.Name,
                    hit.Brand,
                    hit.Price,
                    hit.Currency,
                    hit.VendorProductId,
                    hit.SkipReason,
                    hit.DiscountPercent,
                    group,
                    entry.Reason,
                    AssistantOrderability.OrderableForRequested,
                    Orderable: true);
            })
        ];

        // One pricing resolve for the page + one availability batch (EvaluateOrderability posts once per branch).
        return (items, PricingCalls: 1, AvailabilityPosts: 1);
    }

    private static async Task<Result<IReadOnlyList<AssistantProductHit>>> FetchCandidatesAsync(
        IAssistantCatalogClient catalog,
        Func<string, string, string, Task<Result<string>>> getCatalog,
        AssistantToolScope scope,
        string group,
        string brand,
        string category,
        int page,
        int pageSize,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(brand) && string.IsNullOrWhiteSpace(category) && page == 1)
        {
            return await catalog.SearchAsync(
                scope.Bearer,
                scope.CustomerId,
                scope.StoreId,
                group,
                pageSize,
                cancellationToken);
        }

        // Later pages (and brand/category filters) use the paginated products list so
        // purchasable alternatives beyond the first search page are not dropped.
        string path =
            $"v1/catalog/products?page={page}&pageSize={pageSize}&searchTerm={Uri.EscapeDataString(group)}&category={Uri.EscapeDataString(category ?? string.Empty)}&customerId={scope.CustomerId}&storeId={scope.StoreId}";
        if (!string.IsNullOrWhiteSpace(brand))
        {
            path += $"&searchBrand={Uri.EscapeDataString(brand)}";
        }

        Result<string> cards = await getCatalog("Assistant.Catalog", path, scope.Bearer);
        if (cards.IsFailure)
        {
            return Result.Failure<IReadOnlyList<AssistantProductHit>>(cards.Error);
        }

        try
        {
            return Result.Success(AssistantCatalogHits.Parse(cards.Value, pageSize));
        }
        catch (JsonException)
        {
            return Result.Success<IReadOnlyList<AssistantProductHit>>([]);
        }
    }

    private static async Task<AssistantRankSignals> LoadRankSignalsAsync(
        IAssistantHttpGateway http,
        AssistantToolScope scope,
        int relatedStoreMinSample,
        CancellationToken cancellationToken)
    {
        Task<Result<string>> typicalTask = http.SendAsync(
            "Assistant.Ordering",
            "GET",
            $"v1/orders/typical-basket?customerId={scope.CustomerId}&storeId={scope.StoreId}",
            scope.Bearer,
            null,
            cancellationToken);
        Task<Result<string>> neighbourhoodTask = http.SendAsync(
            "Assistant.Ordering",
            "GET",
            $"v1/orders/neighbourhood-basket?customerId={scope.CustomerId}&storeId={scope.StoreId}",
            scope.Bearer,
            null,
            cancellationToken);
        Result<string>[] baskets = await Task.WhenAll(typicalTask, neighbourhoodTask);

        Dictionary<Guid, int> purchases = ParseBasketScores(baskets[0]);
        Dictionary<Guid, int> related = ParseBasketScores(baskets[1]);
        bool sufficient = related.Count >= Math.Max(1, relatedStoreMinSample);
        return new AssistantRankSignals(purchases, related, sufficient);
    }

    private static Dictionary<Guid, int> ParseBasketScores(Result<string> payload)
    {
        var scores = new Dictionary<Guid, int>();
        if (payload.IsFailure || string.IsNullOrWhiteSpace(payload.Value))
        {
            return scores;
        }

        try
        {
            using var document = JsonDocument.Parse(payload.Value);
            JsonElement root = document.RootElement;
            JsonElement items = root;
            if (root.ValueKind == JsonValueKind.Object)
            {
                if (root.TryGetProperty("value", out JsonElement value) && value.ValueKind == JsonValueKind.Array)
                {
                    items = value;
                }
                else if (root.TryGetProperty("items", out JsonElement nested) && nested.ValueKind == JsonValueKind.Array)
                {
                    items = nested;
                }
                else if (root.TryGetProperty("data", out JsonElement data)
                    && data.ValueKind == JsonValueKind.Object
                    && data.TryGetProperty("items", out JsonElement dataItems))
                {
                    items = dataItems;
                }
            }

            if (items.ValueKind != JsonValueKind.Array)
            {
                return scores;
            }

            int rank = items.GetArrayLength();
            foreach (JsonElement item in items.EnumerateArray())
            {
                if (!TryReadGuid(item, out Guid productId, "productId", "ProductId"))
                {
                    continue;
                }

                int seenIn = ReadInt(item, "seenIn")
                    ?? ReadInt(item, "SeenIn")
                    ?? ReadInt(item, "occasionCount")
                    ?? ReadInt(item, "OccasionCount")
                    ?? rank;
                scores[productId] = Math.Max(scores.GetValueOrDefault(productId), seenIn + rank);
                rank--;
            }
        }
        catch (JsonException)
        {
            return scores;
        }

        return scores;
    }

    private static string ReadString(JsonElement root, string name) =>
        root.TryGetProperty(name, out JsonElement value) && value.ValueKind == JsonValueKind.String
            ? value.GetString() ?? string.Empty
            : string.Empty;

    private static IEnumerable<string> ReadStringList(JsonElement root, string name)
    {
        if (!root.TryGetProperty(name, out JsonElement value) || value.ValueKind != JsonValueKind.Array)
        {
            yield break;
        }

        foreach (JsonElement item in value.EnumerateArray())
        {
            if (item.ValueKind == JsonValueKind.String)
            {
                yield return item.GetString() ?? string.Empty;
            }
        }
    }

    private static bool ReadBool(JsonElement root, string name) =>
        root.TryGetProperty(name, out JsonElement value) && value.ValueKind == JsonValueKind.True;

    private static int ReadInt(JsonElement root, string name, int fallback)
    {
        if (!root.TryGetProperty(name, out JsonElement value))
        {
            return fallback;
        }

        return value.TryGetInt32(out int number) ? number : fallback;
    }

    private static int? ReadInt(JsonElement root, string name)
    {
        if (!root.TryGetProperty(name, out JsonElement value))
        {
            return null;
        }

        return value.TryGetInt32(out int number) ? number : null;
    }

    private static bool TryReadGuid(JsonElement root, out Guid id, params string[] names)
    {
        foreach (string name in names)
        {
            if (root.TryGetProperty(name, out JsonElement value)
                && value.ValueKind == JsonValueKind.String
                && Guid.TryParse(value.GetString(), out id)
                && id != Guid.Empty)
            {
                return true;
            }
        }

        id = Guid.Empty;
        return false;
    }
}
