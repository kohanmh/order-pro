using System.Text.Json;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Assistant.Application.Abstractions.Catalog;
using OrderPro.Modules.Assistant.Application.Abstractions.Http;
using OrderPro.Modules.Assistant.Application.Abstractions.Tools;
using OrderPro.Modules.Assistant.Application.Assistant;
using OrderPro.Modules.Assistant.Application.Commerce;
using OrderPro.Modules.Assistant.Domain;
using OrderPro.Modules.Assistant.Application.Catalog;
using OrderPro.Modules.Assistant.Application.Json;
using OrderPro.Modules.Assistant.Application.Ordering;
using OrderPro.Modules.Assistant.Application.Pricing;
using OrderPro.Modules.Catalog.PublicApi;
using OrderPro.Modules.Customers.PublicApi;
using OrderPro.Modules.Engagement.PublicApi;
using OrderPro.Modules.Ordering.PublicApi;
using OrderPro.Modules.Pricing.PublicApi;

namespace OrderPro.Modules.Assistant.Application.Tools;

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
        string? SubstituteKind = null,
        decimal? BasePrice = null,
        decimal? FinalUnitPrice = null,
        int? Quantity = null,
        decimal? AmountBeforeDiscount = null,
        decimal? DiscountAmount = null,
        decimal? TaxAmount = null,
        decimal? FinalAmount = null,
        bool DiscountConfirmed = false,
        bool DiscountPotential = false,
        string? Unit = null);

    internal static async Task<Result<string>> SearchAsync(
        ICatalogQueryApi catalog,
        IPricingQueryApi pricing,
        IEngagementPricingApi engagement,
        ICustomerStoreAccessApi customers,
        IOrderingCartApi ordering,
        IOrderingPurchaseHistoryApi purchaseHistory,
        IAssistantHttpGateway http,
        JsonElement root,
        AssistantToolScope scope,
        Func<string, string, string, Task<Result<string>>> getCatalog,
        Func<string, CancellationToken, Task<Result<Guid?>>>? resolveBrand,
        int searchPages,
        int pageSize,
        int perGroupLimit,
        int relatedStoreMinSample,
        CancellationToken cancellationToken,
        AssistantSuggestionRankWeights? rankWeights = null)
    {
        string brand = ReadString(root, "brand");
        string category = ReadString(root, "category_slug");
        bool promotionOnly = ReadBool(root, "on_promotion_only") || ReadBool(root, "onPromotionOnly");
        bool preferDiscount = promotionOnly
            || ReadBool(root, "prefer_discount")
            || ReadBool(root, "preferDiscount");
        AssistantSuggestionIntent intent = preferDiscount
            ? AssistantSuggestionIntent.PreferDiscount
            : AssistantSuggestionIntent.General;
        AssistantSuggestionRankWeights weights = rankWeights ?? AssistantSuggestionRankWeights.Default;

        IReadOnlyList<AssistantParsedRequestLine> lines = AssistantRequestLineParser.ParseGroups(
            ReadString(root, "query"),
            ReadStringList(root, "queries"));
        Guid[] brandIds = [.. ReadGuidList(root, "brandIds", "brand_ids")];
        Guid[] requestedVendorIds = [.. ReadGuidList(root, "vendorIds", "vendor_ids")];
        Guid[] vendorIds = RestrictVendorIds(requestedVendorIds);
        if (lines.Count == 0
            && string.IsNullOrWhiteSpace(brand)
            && string.IsNullOrWhiteSpace(category)
            && brandIds.Length == 0
            && vendorIds.Length == 0
            && !promotionOnly)
        {
            return Result.Failure<string>(AssistantErrors.Invalid);
        }

        string query = ReadString(root, "query");
        string[] explicitQueries = [.. ReadStringList(root, "queries")];
        if (query.Length > 0 && explicitQueries.Length > 0)
        {
            IReadOnlyList<string> fromQuery = AssistantQueryGroups.Split(query);
            if (!fromQuery.SequenceEqual(explicitQueries.Select(item => item.Trim()), StringComparer.OrdinalIgnoreCase))
            {
                return Result.Failure<string>(Error.Problem(
                    "Assistant.QueryConflict",
                    "عبارت جست\u200Cوجو با فهرست عبارات یکی نیست. یکی را مشخص کنید."));
            }
        }

        if (requestedVendorIds.Length > 0 && vendorIds.Length == 0)
        {
            return JsonSerializer.Serialize(new
            {
                success = true,
                intent = "general",
                groups = Array.Empty<object>(),
                items = Array.Empty<object>()
            }, AssistantJson.Web);
        }

        if (lines.Count == 0)
        {
            lines = [new AssistantParsedRequestLine(string.Empty, null, null, category.Length > 0 ? category : brand)];
        }

        Guid? brandId = brandIds.Length == 1 ? brandIds[0] : null;
        if (!string.IsNullOrWhiteSpace(brand))
        {
            if (resolveBrand is null)
            {
                return Result.Failure<string>(Error.Problem(
                    "Assistant.BrandUnresolved",
                    "برند درخواستی تعیین نشد و فیلتر برند حذف نمی\u200Cشود."));
            }

            Result<Guid?> resolved = await resolveBrand(brand, cancellationToken);
            if (resolved.IsFailure)
            {
                return Result.Failure<string>(resolved.Error);
            }

            if (resolved.Value is not Guid resolvedId || resolvedId == Guid.Empty)
            {
                return Result.Failure<string>(Error.Problem(
                    "Assistant.BrandUnknown",
                    "برند درخواستی در کاتالوگ پیدا نشد."));
            }

            brandId = resolvedId;
        }

        int pages = Math.Clamp(searchPages, 1, 5);
        int size = Math.Clamp(pageSize, 1, 48);
        int limit = Math.Clamp(
            ReadInt(root, "limit", perGroupLimit),
            1,
            Math.Max(perGroupLimit, 12));

        AssistantRankSignals signals = await LoadRankSignalsAsync(
            ordering,
            purchaseHistory,
            scope,
            relatedStoreMinSample,
            cancellationToken);

        using var fetchGate = new SemaphoreSlim(4, 4);
        Task<GroupCandidates>[] fetchTasks = [.. lines.Select(async line =>
        {
            await fetchGate.WaitAsync(cancellationToken);
            try
            {
                return await FetchGroupCandidatesAsync(
                    scope,
                    getCatalog,
                    line,
                    brandId,
                    brandIds,
                    vendorIds,
                    category,
                    pages,
                    size,
                    cancellationToken);
            }
            finally
            {
                fetchGate.Release();
            }
        })];
        GroupCandidates[] fetched = await Task.WhenAll(fetchTasks);

        List<AssistantProductHit> union = [];
        HashSet<Guid> unionIds = [];
        foreach (GroupCandidates group in fetched)
        {
            foreach (AssistantProductHit hit in group.Candidates)
            {
                if (unionIds.Add(hit.ProductId))
                {
                    union.Add(hit);
                }
            }
        }

        Dictionary<(int Group, Guid ProductId), (decimal Amount, AssistantQuantityUnit Unit, int PricedQuantity)> requests = [];
        Result<IReadOnlyDictionary<Guid, AssistantProductPackaging>> packaging = union.Count == 0
            ? Result.Success<IReadOnlyDictionary<Guid, AssistantProductPackaging>>(new Dictionary<Guid, AssistantProductPackaging>())
            : await AssistantCatalogQueries.GetPackagingAsync(
                catalog,
                scope.CustomerId,
                scope.StoreId,
                scope.UserId,
                [.. union.Select(item => item.ProductId)],
                cancellationToken);
        var buckets = new Dictionary<int, List<AssistantProductHit>>();
        var bucketIds = new Dictionary<int, HashSet<Guid>>();
        for (int groupIndex = 0; groupIndex < fetched.Length; groupIndex++)
        {
            foreach (AssistantProductHit hit in fetched[groupIndex].Candidates)
            {
                (decimal Amount, AssistantQuantityUnit Unit, int PricedQuantity) request = RequestFor(
                    hit,
                    fetched[groupIndex].Line,
                    packaging);
                requests[(groupIndex, hit.ProductId)] = (request.Amount, request.Unit, request.PricedQuantity);
                if (!buckets.TryGetValue(request.PricedQuantity, out List<AssistantProductHit>? bucket))
                {
                    bucket = [];
                    buckets[request.PricedQuantity] = bucket;
                    bucketIds[request.PricedQuantity] = [];
                }

                if (bucketIds[request.PricedQuantity].Add(hit.ProductId))
                {
                    bucket.Add(hit);
                }
            }
        }

        var pricedByQuantity = new Dictionary<(Guid ProductId, int Quantity), AssistantProductHit>();
        int engagementCalls = 0;
        int offerCalls = 0;
        foreach ((int quantity, List<AssistantProductHit> bucket) in buckets)
        {
            var quantities = bucket.ToDictionary(item => item.ProductId, _ => quantity);
            IReadOnlyList<AssistantProductHit> priced = await AssistantPricingQueries.ApplyOffersAsync(
                pricing,
                scope.Bearer,
                scope.CustomerId,
                scope.StoreId,
                scope.UserId,
                bucket,
                quantities,
                cancellationToken);
            offerCalls++;
            AssistantConfirmedPricing.ApplyResult confirmed = await AssistantConfirmedPricing.ApplyAsync(
                engagement,
                customers,
                catalog,
                scope.CustomerId,
                scope.StoreId,
                scope.UserId,
                priced,
                quantities,
                cancellationToken);
            engagementCalls += confirmed.EngagementCalls;
            foreach (AssistantProductHit hit in confirmed.Hits)
            {
                pricedByQuantity[(hit.ProductId, quantity)] = hit;
            }
        }

        var orderRequests = new List<(Guid ProductId, decimal Amount, AssistantQuantityUnit Unit)>();
        var orderedProducts = new HashSet<(Guid ProductId, int Quantity)>();
        foreach (((int Group, Guid ProductId) key, (decimal Amount, AssistantQuantityUnit Unit, int PricedQuantity) request) in requests)
        {
            if (!pricedByQuantity.TryGetValue((key.ProductId, request.PricedQuantity), out AssistantProductHit? hit)
                || !string.IsNullOrWhiteSpace(hit.SkipReason)
                || !orderedProducts.Add((key.ProductId, request.PricedQuantity)))
            {
                continue;
            }

            orderRequests.Add((key.ProductId, request.Amount, request.Unit));
        }

        AssistantCartPurchase.OrderabilityEvaluation orderability = orderRequests.Count == 0
            ? new AssistantCartPurchase.OrderabilityEvaluation(
                new Dictionary<(Guid ProductId, int Quantity), (bool? Orderable, string Status)>(),
                0,
                0)
            : await AssistantCartPurchase.EvaluateOrderabilityDetailedAsync(
                catalog,
                pricing,
                ordering,
                http,
                scope,
                orderRequests,
                cancellationToken);

        var items = new List<SuggestedItem>();
        var groupSummaries = new List<object>();
        for (int groupIndex = 0; groupIndex < fetched.Length; groupIndex++)
        {
            GroupCandidates group = fetched[groupIndex];
            if (group.ErrorCode is not null && group.Candidates.Count == 0)
            {
                groupSummaries.Add(Summary(group.Line, "failed", "unresolved", group.ErrorCode, 0));
                continue;
            }

            SuggestedItem[] ranked = RankGroup(
                group.Line,
                group.Candidates,
                pricedByQuantity,
                requests,
                groupIndex,
                orderability,
                promotionOnly,
                intent,
                brand,
                signals,
                weights,
                limit);
            items.AddRange(ranked);
            string matchState = ranked.Length switch
            {
                0 => "none",
                1 => "single",
                _ => "multiple"
            };
            groupSummaries.Add(Summary(
                group.Line,
                ranked.Length > 0 ? "ok" : "empty",
                matchState,
                null,
                ranked.Length));
        }

        int pricingCalls = offerCalls + orderability.PricingCalls;
        if (items.Count == 0 && fetched.Length > 0 && fetched.All(group => group.ErrorCode is not null))
        {
            string code = fetched[0].ErrorCode ?? "Assistant.DependencyUnavailable";
            return Result.Failure<string>(Error.Problem(
                code,
                "جست\u200Cوجوی کاتالوگ انجام نشد."));
        }

        bool unverified = items.Count == 0
            && orderability.Map.Values.Any(decision => decision.Orderable is null);
        return JsonSerializer.Serialize(new
        {
            success = !unverified,
            status = unverified ? "unverified" : "ok",
            intent = intent == AssistantSuggestionIntent.PreferDiscount ? "prefer_discount" : "general",
            groups = groupSummaries,
            items,
            diagnostics = new
            {
                pricingCalls,
                engagementCalls,
                availabilityBatchPosts = orderability.AvailabilityPosts,
                relatedStoreSampleSufficient = signals.RelatedStoreSampleSufficient,
                cartStatus = signals.CartStatus.ToString()
            }
        }, AssistantJson.Web);
    }

    private sealed record GroupCandidates(
        AssistantParsedRequestLine Line,
        List<AssistantProductHit> Candidates,
        string? ErrorCode);

    private static async Task<GroupCandidates> FetchGroupCandidatesAsync(
        AssistantToolScope scope,
        Func<string, string, string, Task<Result<string>>> getCatalog,
        AssistantParsedRequestLine line,
        Guid? brandId,
        IReadOnlyList<Guid> brandIds,
        IReadOnlyList<Guid> vendorIds,
        string category,
        int pages,
        int pageSize,
        CancellationToken cancellationToken)
    {
        List<AssistantProductHit> candidates = [];
        HashSet<Guid> seen = [];
        string? errorCode = null;
        for (int page = 1; page <= pages; page++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            Result<IReadOnlyList<AssistantProductHit>> pageHits = await FetchCandidatesAsync(
                getCatalog,
                scope,
                line.Query,
                brandId,
                brandIds,
                vendorIds,
                category,
                page,
                pageSize,
                cancellationToken);
            if (pageHits.IsFailure)
            {
                if (candidates.Count == 0)
                {
                    errorCode = pageHits.Error.Code;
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

            if (pageHits.Value.Count < pageSize || addedThisPage == 0)
            {
                break;
            }
        }

        return new GroupCandidates(line, candidates, errorCode);
    }

    private static (decimal Amount, AssistantQuantityUnit Unit, int PricedQuantity) RequestFor(
        AssistantProductHit hit,
        AssistantParsedRequestLine line,
        Result<IReadOnlyDictionary<Guid, AssistantProductPackaging>> packaging)
    {
        AssistantQuantityUnit unit = line.Unit ?? AssistantQuantityUnit.Piece;
        int piecesPerCarton = 1;
        int piecesPerBox = 0;
        int piecesPerPackage = 0;
        int minOrder = 1;
        int packSize = 1;
        if (packaging is { IsSuccess: true }
            && packaging.Value.TryGetValue(hit.ProductId, out AssistantProductPackaging? pack))
        {
            piecesPerCarton = pack.PiecesPerCarton;
            piecesPerBox = pack.PiecesPerBox;
            piecesPerPackage = pack.PiecesPerPackage;
            minOrder = pack.MinOrderQuantity;
            packSize = pack.PackSize;
        }

        decimal amount;
        if (line.Amount is > 0)
        {
            amount = line.Amount.Value;
        }
        else
        {
            amount = AssistantCartQuantity.FirstValidOrderQuantity(minOrder, packSize);
            unit = AssistantQuantityUnit.Piece;
        }

        Result<int> baseQuantity = AssistantCartQuantity.ToBaseQuantity(
            amount,
            unit,
            piecesPerCarton,
            piecesPerBox,
            piecesPerPackage);
        int pricedQuantity = baseQuantity.IsSuccess ? baseQuantity.Value : Math.Max(1, (int)amount);
        return (amount, unit, pricedQuantity);
    }

    private static SuggestedItem[] RankGroup(
        AssistantParsedRequestLine line,
        List<AssistantProductHit> candidates,
        Dictionary<(Guid ProductId, int Quantity), AssistantProductHit> pricedByQuantity,
        Dictionary<(int Group, Guid ProductId), (decimal Amount, AssistantQuantityUnit Unit, int PricedQuantity)> requests,
        int groupIndex,
        AssistantCartPurchase.OrderabilityEvaluation orderability,
        bool promotionOnly,
        AssistantSuggestionIntent intent,
        string brandFilter,
        AssistantRankSignals signals,
        AssistantSuggestionRankWeights rankWeights,
        int limit)
    {
        var orderableHits = new List<AssistantProductHit>();
        foreach (AssistantProductHit candidate in candidates)
        {
            if (!requests.TryGetValue((groupIndex, candidate.ProductId), out (decimal Amount, AssistantQuantityUnit Unit, int PricedQuantity) groupRequest)
                || !pricedByQuantity.TryGetValue((candidate.ProductId, groupRequest.PricedQuantity), out AssistantProductHit? hit))
            {
                continue;
            }

            if (!orderability.Map.TryGetValue((hit.ProductId, groupRequest.PricedQuantity), out (bool? Orderable, string Status) decision))
            {
                continue;
            }

            if (AssistantAttributeMatch.ConflictsWithRequest(hit.Name, hit.Brand, line.Query))
            {
                continue;
            }

            if (decision.Orderable == true && (!promotionOnly || hit.DiscountConfirmed))
            {
                orderableHits.Add(hit);
            }
        }

        IReadOnlyList<(AssistantRankCandidate Candidate, string Reason)> ranked = AssistantSuggestionRanker.Rank(
            orderableHits.Select(hit => new AssistantRankCandidate(
                hit.ProductId,
                line.Query,
                hit.Name,
                hit.Brand,
                hit.DiscountConfirmed ? hit.DiscountPercent : null,
                ConditionsMet: hit.DiscountConfirmed,
                PreferDiscountIntent: intent == AssistantSuggestionIntent.PreferDiscount,
                AttributeMatch: AssistantAttributeMatch.Score(hit.Name, hit.Brand, line.Query, brandFilter))),
            intent,
            signals,
            rankWeights);

        return
        [
            .. ranked.Take(limit).Select(entry =>
            {
                AssistantProductHit hit = orderableHits.First(item => item.ProductId == entry.Candidate.ProductId);
                requests.TryGetValue((groupIndex, hit.ProductId), out (decimal Amount, AssistantQuantityUnit Unit, int PricedQuantity) request);
                return new SuggestedItem(
                    hit.ProductId,
                    hit.Name,
                    hit.Brand,
                    hit.FinalUnitPrice ?? hit.Price,
                    hit.Currency,
                    hit.VendorProductId,
                    hit.SkipReason,
                    DiscountPercent: hit.DiscountConfirmed ? hit.DiscountPercent : null,
                    line.Query,
                    PersianReason(entry.Reason),
                    AssistantOrderability.OrderableForRequested,
                    Orderable: true,
                    BasePrice: hit.BasePrice,
                    FinalUnitPrice: hit.FinalUnitPrice ?? hit.Price,
                    Quantity: hit.PricedQuantity,
                    AmountBeforeDiscount: hit.AmountBeforeDiscount,
                    DiscountAmount: hit.DiscountConfirmed ? hit.DiscountAmount : null,
                    TaxAmount: hit.TaxAmount,
                    FinalAmount: hit.FinalAmount,
                    DiscountConfirmed: hit.DiscountConfirmed,
                    DiscountPotential: hit.DiscountPotential && !hit.DiscountConfirmed,
                    Unit: AssistantCartQuantity.UnitLabel(request.Unit));
            })
        ];
    }

    private static object Summary(
        AssistantParsedRequestLine line,
        string status,
        string matchState,
        string? reason,
        int itemCount) =>
        new
        {
            group = line.Query,
            status,
            matchState,
            reason,
            requestedAmount = line.Amount,
            requestedUnit = line.Unit is null ? null : AssistantCartQuantity.UnitLabel(line.Unit.Value),
            itemCount
        };

    private static async Task<Result<IReadOnlyList<AssistantProductHit>>> FetchCandidatesAsync(
        Func<string, string, string, Task<Result<string>>> getCatalog,
        AssistantToolScope scope,
        string group,
        Guid? brandId,
        IReadOnlyList<Guid> brandIds,
        IReadOnlyList<Guid> vendorIds,
        string category,
        int page,
        int pageSize,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        // Always use storefront-scoped catalog/products (eligibility, brandIds, paging).
        var path = new System.Text.StringBuilder(
            $"v1/catalog/products?page={page}&pageSize={pageSize}&searchTerm={Uri.EscapeDataString(group)}&category={Uri.EscapeDataString(category ?? string.Empty)}&customerId={scope.CustomerId}&storeId={scope.StoreId}");
        IEnumerable<Guid> brands = brandIds;
        if (brandIds.Count == 0 && brandId is Guid resolvedBrand && resolvedBrand != Guid.Empty)
        {
            brands = [resolvedBrand];
        }

        foreach (Guid brand in brands.Where(item => item != Guid.Empty).Distinct())
        {
            path.Append("&brandIds=").Append(brand.ToString("D"));
        }

        foreach (Guid vendor in vendorIds.Where(item => item != Guid.Empty).Distinct())
        {
            path.Append("&vendorIds=").Append(vendor.ToString("D"));
        }

        var catalogWatch = System.Diagnostics.Stopwatch.StartNew();
        Result<string> cards = await getCatalog("Assistant.Catalog", path.ToString(), scope.Bearer);
        catalogWatch.Stop();
        AssistantRequestCache.Current?.NoteStage("assistant.catalog.search", catalogWatch.ElapsedMilliseconds);
        AssistantRequestCache.Current?.NoteCatalogRead(cards.IsSuccess ? cards.Value.Length : 0);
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
            return Result.Failure<IReadOnlyList<AssistantProductHit>>(Error.Problem(
                "Assistant.CatalogPayloadInvalid",
                "پاسخ کاتالوگ خوانده نشد."));
        }
    }

    private static async Task<AssistantRankSignals> LoadRankSignalsAsync(
        IOrderingCartApi ordering,
        IOrderingPurchaseHistoryApi purchaseHistory,
        AssistantToolScope scope,
        int relatedStoreMinSample,
        CancellationToken cancellationToken)
    {
        Task<Result<IReadOnlyList<OrderingTypicalBasketLine>>> typicalTask = ReadOptionalAsync(
            () => purchaseHistory.GetTypicalBasketAsync(
                scope.UserId,
                scope.CustomerId,
                scope.StoreId,
                periodDays: null,
                cancellationToken),
            cancellationToken);
        Task<Result<OrderingNeighbourhoodBasket>> neighbourhoodTask = ReadOptionalAsync(
            () => purchaseHistory.GetNeighbourhoodBasketAsync(
                scope.UserId,
                scope.CustomerId,
                scope.StoreId,
                cancellationToken),
            cancellationToken);
        Task<Result<string>> cartTask = AssistantOrderingQueries.GetCartAsync(
            ordering,
            scope.Bearer,
            scope.UserId,
            scope.CustomerId,
            scope.StoreId,
            cancellationToken);
        await Task.WhenAll(typicalTask, neighbourhoodTask, cartTask);

        Result<IReadOnlyList<OrderingTypicalBasketLine>> typical = await typicalTask;
        Result<OrderingNeighbourhoodBasket> neighbourhood = await neighbourhoodTask;
        Result<string> cart = await cartTask;
        Dictionary<Guid, int> purchases = typical.IsSuccess
            ? ScoresFromLines(typical.Value)
            : [];
        NeighbourhoodRankParse relatedParse = ParseNeighbourhood(neighbourhood);
        CartProductParseResult cartProducts = ParseCartProductIds(cart, scope.CustomerId);
        // Failed / incomplete cart must not invent "forgotten" for every typical purchase.
        HashSet<Guid> forgotten = cartProducts.Trusted
            ? [.. purchases.Keys.Where(id => !cartProducts.ProductIds.Contains(id))]
            : [];
        // Sample sufficiency is independent nearby stores, never distinct product ids.
        bool sufficient = relatedParse.SampleSufficient
            && relatedParse.IndependentStoreCount >= Math.Max(1, relatedStoreMinSample);
        return new AssistantRankSignals(
            purchases,
            sufficient ? relatedParse.Scores : new Dictionary<Guid, int>(),
            sufficient,
            forgotten,
            cartProducts.Status);
    }

    private static async Task<Result<T>> ReadOptionalAsync<T>(
        Func<Task<Result<T>>> read,
        CancellationToken cancellationToken)
    {
        try
        {
            return await read();
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception)
        {
            return Result.Failure<T>(AssistantErrors.DependencyUnavailable);
        }
    }

    private static Dictionary<Guid, int> ScoresFromLines(IReadOnlyList<OrderingTypicalBasketLine> lines)
    {
        var scores = new Dictionary<Guid, int>();
        int rank = lines.Count;
        foreach (OrderingTypicalBasketLine line in lines)
        {
            if (line.ProductId == Guid.Empty)
            {
                continue;
            }

            int seenIn = line.SeenIn > 0 ? line.SeenIn : line.OccasionCount;
            scores[line.ProductId] = Math.Max(scores.GetValueOrDefault(line.ProductId), seenIn + rank);
            rank--;
        }

        return scores;
    }

    private static NeighbourhoodRankParse ParseNeighbourhood(Result<OrderingNeighbourhoodBasket> payload)
    {
        if (payload.IsFailure)
        {
            return new NeighbourhoodRankParse(false, 0, []);
        }

        OrderingNeighbourhoodBasket basket = payload.Value;
        bool sufficient = basket.SampleSufficient
            && string.Equals(basket.Source, "nearby_stores", StringComparison.OrdinalIgnoreCase);
        return new NeighbourhoodRankParse(
            sufficient,
            basket.IndependentStoreCount,
            sufficient ? ScoresFromLines(basket.Items) : []);
    }

    private readonly record struct NeighbourhoodRankParse(
        bool SampleSufficient,
        int IndependentStoreCount,
        Dictionary<Guid, int> Scores);

    private static NeighbourhoodRankParse ParseNeighbourhoodScores(Result<string> payload)
    {
        if (payload.IsFailure || string.IsNullOrWhiteSpace(payload.Value))
        {
            return new NeighbourhoodRankParse(false, 0, new Dictionary<Guid, int>());
        }

        try
        {
            using var document = JsonDocument.Parse(payload.Value);
            JsonElement root = document.RootElement;
            if (root.ValueKind == JsonValueKind.Object
                && root.TryGetProperty("data", out JsonElement data)
                && data.ValueKind == JsonValueKind.Object)
            {
                root = data;
            }

            if (root.ValueKind == JsonValueKind.Object
                && root.TryGetProperty("value", out JsonElement value)
                && value.ValueKind == JsonValueKind.Object)
            {
                root = value;
            }

            if (root.ValueKind == JsonValueKind.Array)
            {
                // Legacy list payload — cannot prove independent-store sample size.
                return new NeighbourhoodRankParse(false, 0, ParseBasketScores(payload));
            }

            bool sampleSufficient = ReadBool(root, "sampleSufficient")
                || ReadBool(root, "SampleSufficient");
            int independentStores = ReadInt(root, "independentStoreCount", 0);
            if (independentStores <= 0)
            {
                independentStores = ReadInt(root, "IndependentStoreCount", 0);
            }

            string source = ReadString(root, "source");
            if (string.IsNullOrWhiteSpace(source))
            {
                source = ReadString(root, "Source");
            }

            // Never treat non-geo fallback as neighbourhood popularity.
            if (!string.Equals(source, "nearby_stores", StringComparison.OrdinalIgnoreCase))
            {
                sampleSufficient = false;
            }

            Dictionary<Guid, int> scores = new();
            if (root.TryGetProperty("items", out JsonElement items)
                || root.TryGetProperty("Items", out items))
            {
                scores = ParseBasketScores(Result.Success(items.GetRawText()));
            }

            return new NeighbourhoodRankParse(sampleSufficient, independentStores, scores);
        }
        catch (JsonException)
        {
            return new NeighbourhoodRankParse(false, 0, new Dictionary<Guid, int>());
        }
    }

    internal readonly record struct CartProductParseResult(
        bool Trusted,
        HashSet<Guid> ProductIds,
        AssistantCartStatus Status);

    /// <summary>
    /// Shared cart reader — incomplete/invalid rows are never Trusted.
    /// </summary>
    internal static CartProductParseResult ParseCartProductIds(Result<string> payload) =>
        ParseCartProductIds(payload, expectedCustomerId: Guid.Empty);

    internal static CartProductParseResult ParseCartProductIds(Result<string> payload, Guid expectedCustomerId)
    {
        AssistantCartSnapshot snapshot = AssistantCartSnapshotReader.FromResult(payload, expectedCustomerId);
        return new CartProductParseResult(
            snapshot.IsTrusted,
            snapshot.ProductIds,
            snapshot.Status);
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
        root.ValueKind == JsonValueKind.Object
        && root.TryGetProperty(name, out JsonElement value)
        && value.ValueKind == JsonValueKind.String
            ? value.GetString() ?? string.Empty
            : string.Empty;

    private static Guid[] RestrictVendorIds(Guid[] requested)
    {
        CustomerCommerceScope? commerce = AssistantRequestCache.Current?.Commerce;
        if (commerce is not { Accessible: true } || requested.Length == 0)
        {
            return requested;
        }

        HashSet<Guid> allowed = [.. commerce.AllowedVendorIds];
        return [.. requested.Where(allowed.Contains)];
    }

    private static IEnumerable<Guid> ReadGuidList(JsonElement root, params string[] names)
    {
        if (root.ValueKind != JsonValueKind.Object)
        {
            yield break;
        }

        foreach (string name in names)
        {
            if (!root.TryGetProperty(name, out JsonElement value) || value.ValueKind != JsonValueKind.Array)
            {
                continue;
            }

            foreach (JsonElement item in value.EnumerateArray())
            {
                if (item.ValueKind == JsonValueKind.String && Guid.TryParse(item.GetString(), out Guid parsed) && parsed != Guid.Empty)
                {
                    yield return parsed;
                }
            }
        }
    }

    private static IEnumerable<string> ReadStringList(JsonElement root, string name)
    {
        if (root.ValueKind != JsonValueKind.Object
            || !root.TryGetProperty(name, out JsonElement value)
            || value.ValueKind != JsonValueKind.Array)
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
        if (root.ValueKind != JsonValueKind.Object || !root.TryGetProperty(name, out JsonElement value))
        {
            return fallback;
        }

        return value.ValueKind == JsonValueKind.Number && value.TryGetInt32(out int number) ? number : fallback;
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

    private static string PersianReason(string reason) => reason switch
    {
        AssistantSuggestionRanker.ReasonAttributeMatch => "با ویژگی درخواستی یکی است و قابل خرید است.",
        AssistantSuggestionRanker.ReasonValidatedDiscount => "تخفیف این تعداد تأیید شده است.",
        AssistantSuggestionRanker.ReasonForgotten => "در خریدهای قبلی همین فروشگاه بوده و الان در سبد نیست.",
        AssistantSuggestionRanker.ReasonPreviouslyPurchased => "قبلاً در همین فروشگاه خریده شده است.",
        AssistantSuggestionRanker.ReasonRelatedStorePopular => "در نمونه کافی فروشگاه\u200Cهای اطراف پرتکرار بوده است.",
        _ => "با درخواست مرتبط و برای مقدار خواسته\u200Cشده قابل خرید است."
    };

}
