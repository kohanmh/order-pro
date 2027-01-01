using System.Text.Json;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Assistant.Application.Abstractions.Catalog;
using OrderPro.Modules.Assistant.Application.Abstractions.Http;
using OrderPro.Modules.Assistant.Application.Abstractions.Pricing;
using OrderPro.Modules.Assistant.Application.Abstractions.Tools;
using OrderPro.Modules.Assistant.Application.Assistant;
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

internal static class AssistantCartPurchase
{
    internal sealed record PreparedLine(
        Guid ProductId,
        string Name,
        AssistantQuantityUnit Unit,
        decimal RequestedAmount,
        int BaseQuantity,
        Guid? VendorBranchId,
        Guid? VendorProductId,
        string? RejectReason);

    private sealed record CartOutcomeLine(
        Guid ProductId,
        string Name,
        string Unit,
        decimal RequestedQuantity,
        int BaseQuantity,
        int AddedQuantity,
        string? ReasonCode,
        string Status);

    internal sealed record CartLineQuantity(
        Guid ProductId,
        Guid? VendorProductId,
        Guid? VendorBranchId,
        int Quantity);

    private const int AvailabilityBatchLimit = 24;

    internal sealed record OrderabilityEvaluation(
        IReadOnlyDictionary<(Guid ProductId, int Quantity), (bool? Orderable, string Status)> Map,
        int PricingCalls,
        int AvailabilityPosts);

    /// <summary>
    /// Batch offer + branch stock check. Returns orderability only (never raw stock quantities).
    /// </summary>
    internal static async Task<IReadOnlyDictionary<Guid, (bool? Orderable, string Status)>> EvaluateOrderabilityAsync(
        ICatalogQueryApi catalog,
        IPricingQueryApi pricing,
        IOrderingCartApi ordering,
        IAssistantHttpGateway http,
        AssistantToolScope scope,
        IReadOnlyList<(Guid ProductId, decimal Amount, AssistantQuantityUnit Unit)> requests,
        CancellationToken cancellationToken)
    {
        OrderabilityEvaluation evaluated = await EvaluateOrderabilityDetailedAsync(
            catalog,
            pricing,
            ordering,
            http,
            scope,
            requests,
            cancellationToken);
        var collapsed = new Dictionary<Guid, (bool? Orderable, string Status)>();
        foreach (((Guid ProductId, int Quantity) key, (bool? Orderable, string Status) value) in evaluated.Map)
        {
            collapsed[key.ProductId] = value;
        }

        return collapsed;
    }

    internal static async Task<OrderabilityEvaluation> EvaluateOrderabilityDetailedAsync(
        ICatalogQueryApi catalog,
        IPricingQueryApi pricing,
        IOrderingCartApi ordering,
        IAssistantHttpGateway http,
        AssistantToolScope scope,
        IReadOnlyList<(Guid ProductId, decimal Amount, AssistantQuantityUnit Unit)> requests,
        CancellationToken cancellationToken)
    {
        var map = new Dictionary<(Guid ProductId, int Quantity), (bool? Orderable, string Status)>();
        if (requests.Count == 0)
        {
            return new OrderabilityEvaluation(map, 0, 0);
        }

        Result<(IReadOnlyList<PreparedLine> Lines, int PricingCalls)> prepared = await PrepareLinesDetailedAsync(
            catalog,
            pricing,
            scope,
            requests,
            enforceShownList: false,
            cancellationToken);
        if (prepared.IsFailure)
        {
            foreach ((Guid ProductId, decimal Amount, AssistantQuantityUnit Unit) request in requests)
            {
                map[(request.ProductId, Math.Max(1, (int)request.Amount))] = (null, "offer_or_packaging_failed");
            }

            return new OrderabilityEvaluation(map, 0, 0);
        }

        Result<IReadOnlyList<CartLineQuantity>> cart = await LoadCartSnapshotAsync(ordering, scope, cancellationToken);
        PreparedLine[] offerable = [.. prepared.Value.Lines.Where(line => line.RejectReason is null)];
        (IReadOnlyDictionary<(Guid VendorBranchId, Guid ProductId), Result<decimal>> StockByKey, int AvailabilityPosts) stock =
            cart.IsSuccess
                ? await LoadBranchAvailabilityDetailedAsync(http, scope, offerable, cancellationToken)
                : (new Dictionary<(Guid VendorBranchId, Guid ProductId), Result<decimal>>(), 0);
        IReadOnlyDictionary<(Guid VendorBranchId, Guid ProductId), Result<decimal>> stockByKey = stock.StockByKey;

        foreach (PreparedLine line in prepared.Value.Lines)
        {
            if (line.RejectReason is not null)
            {
                map[(line.ProductId, line.BaseQuantity)] = (false, line.RejectReason);
                continue;
            }

            if (cart.IsFailure)
            {
                map[(line.ProductId, line.BaseQuantity)] = (null, "cart_read_failed");
                continue;
            }

            Result<decimal> available = ResolveStock(stockByKey, line);
            if (available.IsFailure)
            {
                map[(line.ProductId, line.BaseQuantity)] = (null, "availability_check_failed");
                continue;
            }

            int existing = ReadExistingCartQuantity(cart.Value, line);
            bool enough = available.Value >= line.BaseQuantity + existing;
            map[(line.ProductId, line.BaseQuantity)] = (enough, enough ? "orderable" : "insufficient_stock");
        }

        return new OrderabilityEvaluation(map, prepared.Value.PricingCalls, stock.AvailabilityPosts);
    }

    internal static async Task<Result<string>> CheckAvailabilityAsync(
        ICatalogQueryApi catalog,
        IPricingQueryApi pricing,
        IOrderingCartApi ordering,
        IAssistantHttpGateway http,
        JsonElement root,
        AssistantToolScope scope,
        CancellationToken cancellationToken,
        IEngagementPricingApi? engagement = null,
        ICustomerStoreAccessApi? customers = null)
    {
        Guid[] productIds = ReadProductIds(root);
        if (productIds.Length == 0)
        {
            return Result.Failure<string>(AssistantErrors.Invalid);
        }

        if (!AssistantCartQuantity.TryParseUnit(ReadString(root, "unit"), out AssistantQuantityUnit unit))
        {
            return Result.Failure<string>(Error.Problem(
                "Assistant.InvalidUnit",
                "واحد باید عدد یا کارتن باشد."));
        }

        decimal requestedAmount = ReadDecimal(root, "quantity", fallback: 0m);
        Result<IReadOnlyList<PreparedLine>> prepared = await PrepareLinesAsync(
            catalog,
            pricing,
            scope,
            productIds.Select(id => (id, requestedAmount, unit)).ToArray(),
            enforceShownList: false,
            cancellationToken);
        if (prepared.IsFailure)
        {
            return Result.Failure<string>(prepared.Error);
        }

        Result<IReadOnlyList<CartLineQuantity>> cart = await LoadCartSnapshotAsync(ordering, scope, cancellationToken);
        PreparedLine[] offerable = [.. prepared.Value.Where(line => line.RejectReason is null)];
        IReadOnlyDictionary<(Guid VendorBranchId, Guid ProductId), Result<decimal>> stockByKey =
            cart.IsSuccess
                ? await LoadBranchAvailabilityAsync(http, scope, offerable, cancellationToken)
                : new Dictionary<(Guid VendorBranchId, Guid ProductId), Result<decimal>>();

        var items = new List<object>();
        foreach (PreparedLine line in prepared.Value)
        {
            if (line.RejectReason is not null)
            {
                items.Add(AvailabilityItem(
                    line,
                    orderable: false,
                    status: line.RejectReason,
                    orderabilityStatus: AssistantOrderability.NotOrderableForRequested));
                continue;
            }

            if (cart.IsFailure)
            {
                items.Add(AvailabilityItem(
                    line,
                    orderable: false,
                    status: "cart_read_failed",
                    orderabilityStatus: AssistantOrderability.Unverified,
                    detail: cart.Error.Code));
                continue;
            }

            Result<decimal> stock = ResolveStock(stockByKey, line);
            if (stock.IsFailure)
            {
                items.Add(AvailabilityItem(
                    line,
                    orderable: false,
                    status: "availability_check_failed",
                    orderabilityStatus: AssistantOrderability.Unverified,
                    detail: stock.Error.Code));
                continue;
            }

            int existing = ReadExistingCartQuantity(cart.Value, line);
            int required = line.BaseQuantity + existing;
            bool enough = stock.Value >= required;
            items.Add(AvailabilityItem(
                line,
                orderable: enough,
                status: enough ? "orderable" : "insufficient_stock",
                orderabilityStatus: AssistantOrderability.FromDecision(enough),
                existingCartQuantity: existing,
                requiredQuantity: required));
        }

        object[] substitutes = [];
        if (productIds.Length == 1
            && items.Count == 1
            && items[0] is { } first
            && IsNotOrderablePayload(first))
        {
            Result<object[]> loaded = await LoadPurchasableSubstitutesAsync(
                catalog,
                pricing,
                ordering,
                http,
                scope,
                productIds[0],
                requestedAmount,
                unit,
                cancellationToken,
                engagement,
                customers);
            if (loaded.IsSuccess)
            {
                substitutes = loaded.Value;
            }
        }

        bool unverified = cart.IsFailure
            || items.Any(item => JsonSerializer.Serialize(item, AssistantJson.Web)
                .Contains(AssistantOrderability.Unverified, StringComparison.Ordinal));
        return JsonSerializer.Serialize(
            new
            {
                success = !unverified,
                status = unverified ? "unverified" : "ok",
                storeId = scope.StoreId,
                items,
                substitutes,
                substituteKind = substitutes.Length > 0 ? "alternate_available" : null,
                requiresConfirmation = substitutes.Length > 0
            },
            AssistantJson.Web);
    }

    private static bool IsNotOrderablePayload(object item)
    {
        string json = JsonSerializer.Serialize(item, AssistantJson.Web);
        try
        {
            using var document = JsonDocument.Parse(json);
            if (document.RootElement.TryGetProperty("orderable", out JsonElement orderable)
                && orderable.ValueKind == JsonValueKind.True)
            {
                return false;
            }

            if (document.RootElement.TryGetProperty("orderabilityStatus", out JsonElement status)
                && status.ValueKind == JsonValueKind.String
                && string.Equals(
                    status.GetString(),
                    AssistantOrderability.OrderableForRequested,
                    StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }

            return true;
        }
        catch (JsonException)
        {
            return true;
        }
    }

    internal static Task<Result<object[]>> SuggestSubstitutesAsync(
        ICatalogQueryApi catalog,
        IPricingQueryApi pricing,
        IOrderingCartApi ordering,
        IAssistantHttpGateway http,
        AssistantToolScope scope,
        Guid productId,
        decimal requestedAmount,
        AssistantQuantityUnit unit,
        CancellationToken cancellationToken,
        IEngagementPricingApi? engagement = null,
        ICustomerStoreAccessApi? customers = null,
        int limit = 4) =>
        LoadPurchasableSubstitutesAsync(
            catalog,
            pricing,
            ordering,
            http,
            scope,
            productId,
            requestedAmount,
            unit,
            cancellationToken,
            engagement,
            customers,
            limit);

    private static async Task<Result<object[]>> LoadPurchasableSubstitutesAsync(
        ICatalogQueryApi catalog,
        IPricingQueryApi pricing,
        IOrderingCartApi ordering,
        IAssistantHttpGateway http,
        AssistantToolScope scope,
        Guid productId,
        decimal requestedAmount,
        AssistantQuantityUnit unit,
        CancellationToken cancellationToken,
        IEngagementPricingApi? engagement = null,
        ICustomerStoreAccessApi? customers = null,
        int limit = 4)
    {
        int take = Math.Clamp(limit, 1, 8);
        Result<string> raw = await http.SendAsync(
            "Assistant.Catalog",
            "GET",
            $"v1/catalog/products/{productId:D}/substitutes?limit=8&customerId={scope.CustomerId}&storeId={scope.StoreId}",
            scope.Bearer,
            null,
            cancellationToken);
        if (raw.IsFailure)
        {
            return Result.Failure<object[]>(raw.Error);
        }

        IReadOnlyList<AssistantProductHit> hits;
        try
        {
            hits = AssistantCatalogHits.Parse(raw.Value, 8);
        }
        catch (JsonException)
        {
            return Result.Failure<object[]>(Error.Problem(
                "Assistant.CatalogPayloadInvalid",
                "پاسخ جایگزین\u200Cها خوانده نشد."));
        }

        hits = [.. hits.Where(item => item.ProductId != productId).Take(8)];
        if (hits.Count == 0)
        {
            return Result.Success<object[]>([]);
        }

        IReadOnlyList<AssistantProductHit> priced = await AssistantPricingQueries.ApplyOffersAsync(
            pricing,
            scope.Bearer,
            scope.CustomerId,
            scope.StoreId,
            scope.UserId,
            hits,
            cancellationToken);
        if (engagement is not null && customers is not null)
        {
            AssistantConfirmedPricing.ApplyResult confirmed = await AssistantConfirmedPricing.ApplyAsync(
                engagement,
                customers,
                catalog,
                scope.CustomerId,
                scope.StoreId,
                scope.UserId,
                priced,
                quantities: null,
                cancellationToken);
            priced = confirmed.Hits;
        }

        IReadOnlyDictionary<Guid, (bool? Orderable, string Status)> orderability =
            await EvaluateOrderabilityAsync(
                catalog,
                pricing,
                ordering,
                http,
                scope,
                priced.Select(item => (item.ProductId, requestedAmount, unit)).ToArray(),
                cancellationToken);

        AssistantProductHit[] orderable =
        [
            .. priced.Where(item => orderability.TryGetValue(item.ProductId, out (bool? Orderable, string Status) decision)
                && decision.Orderable == true)
        ];
        if (orderable.Length == 0)
        {
            return Result.Success<object[]>([]);
        }

        AssistantSubstituteSource source = await LoadSubstituteSourceAsync(
            catalog,
            http,
            scope,
            productId,
            cancellationToken);
        IReadOnlyList<(AssistantSubstituteCandidate Candidate, string Kind)> ranked =
            AssistantSubstituteRanker.Rank(
                source,
                orderable.Select(item => new AssistantSubstituteCandidate(
                    item.ProductId,
                    item.Name,
                    item.Brand,
                    item.PiecesPerCarton,
                    item.FinalUnitPrice ?? item.Price,
                    item.DiscountConfirmed)));
        Dictionary<Guid, AssistantProductHit> byId = orderable.ToDictionary(item => item.ProductId);
        object[] rankedItems =
        [
            .. ranked.Take(take).Select(entry =>
            {
                AssistantProductHit item = byId[entry.Candidate.ProductId];
                return (object)new
                {
                    productId = item.ProductId,
                    name = item.Name,
                    brand = item.Brand,
                    price = item.FinalUnitPrice ?? item.Price,
                    currency = item.Currency,
                    vendorProductId = item.VendorProductId,
                    discountPercent = item.DiscountConfirmed ? item.DiscountPercent : null,
                    discountConfirmed = item.DiscountConfirmed,
                    discountPotential = item.DiscountPotential && !item.DiscountConfirmed,
                    orderable = true,
                    orderabilityStatus = AssistantOrderability.OrderableForRequested,
                    substituteKind = entry.Kind,
                    requiresConfirmation = true,
                    suggestionReason = entry.Kind
                };
            })
        ];
        return Result.Success(rankedItems);
    }

    private static async Task<AssistantSubstituteSource> LoadSubstituteSourceAsync(
        ICatalogQueryApi catalog,
        IAssistantHttpGateway http,
        AssistantToolScope scope,
        Guid productId,
        CancellationToken cancellationToken)
    {
        Result<IReadOnlyDictionary<Guid, AssistantProductPackaging>> packaging =
            await AssistantCatalogQueries.GetPackagingAsync(
                catalog,
                scope.CustomerId,
                scope.StoreId,
                scope.UserId,
                [productId],
                cancellationToken);
        string name = productId.ToString("D");
        int? pieces = null;
        if (packaging.IsSuccess
            && packaging.Value.TryGetValue(productId, out AssistantProductPackaging? pack))
        {
            name = pack.Name;
            pieces = pack.PiecesPerCarton;
        }

        string? brand = null;
        decimal? price = null;
        Result<string> card = await http.SendAsync(
            "Assistant.Catalog",
            "GET",
            $"v1/catalog/products/{productId:D}?customerId={scope.CustomerId}&storeId={scope.StoreId}",
            scope.Bearer,
            null,
            cancellationToken);
        if (card.IsSuccess)
        {
            try
            {
                IReadOnlyList<AssistantProductHit> parsed = AssistantCatalogHits.Parse(card.Value, 1);
                AssistantProductHit? hit = null;
                if (parsed.Count > 0)
                {
                    hit = parsed[0];
                }
                else
                {
                    IReadOnlyList<AssistantProductHit> wrapped = AssistantCatalogHits.Parse(
                        "{\"items\":[" + card.Value + "]}",
                        1);
                    if (wrapped.Count > 0)
                    {
                        hit = wrapped[0];
                    }
                }
                if (hit is not null)
                {
                    if (!string.IsNullOrWhiteSpace(hit.Name))
                    {
                        name = hit.Name;
                    }

                    brand = hit.Brand;
                    price = hit.Price;
                    pieces ??= hit.PiecesPerCarton;
                }
            }
            catch (JsonException)
            {
                brand = null;
            }
        }

        return new AssistantSubstituteSource(name, brand, pieces, price);
    }

    private static object AvailabilityItem(
        PreparedLine line,
        bool orderable,
        string status,
        string orderabilityStatus,
        string? detail = null,
        int? existingCartQuantity = null,
        int? requiredQuantity = null) =>
        new
        {
            productId = line.ProductId,
            name = line.Name,
            unit = AssistantCartQuantity.UnitLabel(line.Unit),
            requestedQuantity = line.RequestedAmount,
            baseQuantity = line.BaseQuantity,
            existingCartQuantity,
            requiredQuantity,
            vendorBranchId = line.VendorBranchId,
            orderable,
            inStock = orderable,
            status,
            orderabilityStatus,
            detail
        };

    internal static async Task<Result<string>> AddPreparedAsync(
        ICatalogQueryApi catalog,
        IPricingQueryApi pricing,
        IOrderingCartApi ordering,
        IAssistantHttpGateway http,
        IReadOnlyList<(Guid ProductId, decimal Amount, AssistantQuantityUnit Unit)> requests,
        AssistantToolScope scope,
        string idempotencyKey,
        bool onlyAvailable,
        CancellationToken cancellationToken)
    {
        Result<IReadOnlyList<PreparedLine>> prepared = await PrepareLinesAsync(
            catalog,
            pricing,
            scope,
            requests.Select(item => (item.ProductId, item.Amount, item.Unit)).ToArray(),
            enforceShownList: true,
            cancellationToken);
        if (prepared.IsFailure)
        {
            return Result.Failure<string>(prepared.Error);
        }

        Result<IReadOnlyList<CartLineQuantity>>? cart = null;
        IReadOnlyDictionary<(Guid VendorBranchId, Guid ProductId), Result<decimal>>? stockByKey = null;
        if (onlyAvailable)
        {
            cart = await LoadCartSnapshotAsync(ordering, scope, cancellationToken);
            stockByKey = cart is { IsSuccess: true }
                ? await LoadBranchAvailabilityAsync(
                    http,
                    scope,
                    prepared.Value.Where(line => line.RejectReason is null).ToArray(),
                    cancellationToken)
                : new Dictionary<(Guid VendorBranchId, Guid ProductId), Result<decimal>>();
        }

        var liveChecked = new List<PreparedLine>();
        foreach (PreparedLine line in prepared.Value)
        {
            if (line.RejectReason is not null || !onlyAvailable)
            {
                liveChecked.Add(line);
                continue;
            }

            if (cart is not { IsSuccess: true })
            {
                liveChecked.Add(line with { RejectReason = "cart_read_failed" });
                continue;
            }

            Result<decimal> stock = ResolveStock(stockByKey!, line);
            if (stock.IsFailure)
            {
                liveChecked.Add(line with { RejectReason = "availability_check_failed" });
                continue;
            }

            int existing = ReadExistingCartQuantity(cart.Value, line);
            if (stock.Value < line.BaseQuantity + existing)
            {
                liveChecked.Add(line with { RejectReason = "insufficient_stock" });
                continue;
            }

            liveChecked.Add(line);
        }

        List<CartOutcomeLine> rejected =
        [
            .. liveChecked
                .Where(line => line.RejectReason is not null)
                .Select(line => new CartOutcomeLine(
                    line.ProductId,
                    line.Name,
                    AssistantCartQuantity.UnitLabel(line.Unit),
                    line.RequestedAmount,
                    line.BaseQuantity,
                    0,
                    line.RejectReason,
                    "rejected"))
        ];

        (Guid ProductId, int Quantity)[] eligible =
        [
            .. liveChecked
                .Where(line => line.RejectReason is null)
                .Select(line => (line.ProductId, line.BaseQuantity))
        ];

        if (eligible.Length == 0)
        {
            return JsonSerializer.Serialize(new
            {
                success = false,
                added = Array.Empty<object>(),
                skipped = rejected,
                idempotencyKey,
                summary = AssistantCartAddSummary.Format(0, rejected.Count),
                message = "هیچ کالای واجد شرایطی برای افزودن به سبد نماند."
            }, AssistantJson.Web);
        }

        Result<string> posted = await AssistantOrderingQueries.AddProductsAsync(
            ordering,
            scope.Bearer,
            scope.UserId,
            scope.CustomerId,
            scope.StoreId,
            eligible,
            idempotencyKey,
            cancellationToken,
            allowPartialStockFailures: onlyAvailable);
        if (posted.IsFailure)
        {
            return posted;
        }

        return await MergeAddResultAsync(
            ordering,
            scope,
            posted.Value,
            liveChecked,
            rejected,
            idempotencyKey,
            cancellationToken);
    }

    private static async Task<string> MergeAddResultAsync(
        IOrderingCartApi ordering,
        AssistantToolScope scope,
        string orderingJson,
        IReadOnlyList<PreparedLine> prepared,
        List<CartOutcomeLine> preRejected,
        string idempotencyKey,
        CancellationToken cancellationToken)
    {
        try
        {
            using var document = JsonDocument.Parse(orderingJson);
            JsonElement envelope = document.RootElement;
            if (envelope.TryGetProperty("success", out JsonElement wrapperSuccess)
                && wrapperSuccess.ValueKind == JsonValueKind.False
                && !envelope.TryGetProperty("result", out _))
            {
                string message = ReadString(envelope, "message");
                if (string.IsNullOrWhiteSpace(message))
                {
                    message = "افزودن محصول به سبد انجام نشد.";
                }

                return JsonSerializer.Serialize(new
                {
                    success = false,
                    status = LooksLikeUncertainTransport(envelope)
                        || string.Equals(ReadString(envelope, "outcome"), "unknown", StringComparison.OrdinalIgnoreCase)
                        ? "unknown"
                        : "failed",
                    idempotencyKey,
                    added = Array.Empty<CartOutcomeLine>(),
                    skipped = preRejected,
                    message
                }, AssistantJson.Web);
            }

            JsonElement snapshot = UnwrapOrderingSnapshot(envelope);
            Guid? cartId = ReadGuidProperty(snapshot, "cartId") ?? ReadGuidProperty(envelope, "cartId");
            bool replayed = ReadBoolAny(snapshot, "replayed") || ReadBoolAny(envelope, "replayed");
            Dictionary<Guid, int> reportedAdded = ReadLineQuantities(snapshot, "added");
            Dictionary<Guid, string> reportedSkipped = ReadSkipReasons(snapshot, "skipped");

            ReadEmbeddedCartSnapshot(snapshot, out string cartStatus);
            bool wireCoversPrepared = prepared
                .Where(line => line.RejectReason is null)
                .All(line =>
                    reportedAdded.ContainsKey(line.ProductId)
                    || reportedSkipped.ContainsKey(line.ProductId));
            string? refreshedRowVersion = null;
            // A cut or incomplete Ordering response is reconciled by operation id and
            // cart version. Cart quantity change is not evidence that this line was added.
            if (!wireCoversPrepared)
            {
                Result<string> refreshedCart = await AssistantOrderingQueries.GetCartAsync(
                    ordering,
                    scope.Bearer,
                    scope.UserId,
                    scope.CustomerId,
                    scope.StoreId,
                    cancellationToken);
                if (refreshedCart.IsSuccess)
                {
                    refreshedRowVersion = ReadRowVersion(refreshedCart.Value);
                    cartStatus = "refreshed";
                }
            }

            var added = new List<CartOutcomeLine>();
            var skipped = new List<CartOutcomeLine>(preRejected);
            var unknown = new List<CartOutcomeLine>();
            foreach (PreparedLine line in prepared.Where(line => line.RejectReason is null))
            {
                reportedAdded.TryGetValue(line.ProductId, out int wireAdded);
                if (reportedSkipped.TryGetValue(line.ProductId, out string? skipReason))
                {
                    skipped.Add(ToOutcomeLine(line, 0, skipReason, "skipped"));
                    continue;
                }

                if (wireAdded > 0)
                {
                    string lineStatus = replayed ? "duplicate" : "added";
                    added.Add(ToOutcomeLine(line, wireAdded, replayed ? "replayed" : null, lineStatus));
                    continue;
                }

                unknown.Add(ToOutcomeLine(line, 0, "result_unconfirmed", "unknown"));
            }

            skipped.AddRange(unknown);

            string? rowVersion = null;
            JsonElement? cart = null;
            if (snapshot.TryGetProperty("cart", out JsonElement cartNode)
                && cartNode.ValueKind == JsonValueKind.Object)
            {
                rowVersion = ReadString(cartNode, "rowVersion");
                if (string.IsNullOrWhiteSpace(rowVersion))
                {
                    rowVersion = ReadString(cartNode, "RowVersion");
                }

                cart = JsonSerializer.Deserialize<JsonElement>(
                    AssistantStockPrivacy.Redact("get_cart", cartNode.GetRawText()));
            }

            string summary = AssistantCartAddSummary.Format(added.Count, skipped.Count);

            if (string.IsNullOrWhiteSpace(rowVersion))
            {
                rowVersion = refreshedRowVersion;
            }

            bool success = added.Count > 0 && unknown.Count == 0;
            if (unknown.Count > 0)
            {
                return JsonSerializer.Serialize(new
                {
                    success = false,
                    status = "unknown",
                    idempotencyKey,
                    cartId,
                    replayed,
                    rowVersion,
                    cartStatus,
                    cart,
                    added,
                    skipped,
                    unknown,
                    summary,
                    message = "نتیجه ثبت این درخواست با شناسه عملیات و نسخه سبد قطعی نشد. از تغییر تعداد سبد موفقیت یک قلم حدس زده نمی\u200Cشود."
                }, AssistantJson.Web);
            }

            if (!success
                && skipped.Count == 0
                && preRejected.Count == 0
                && !snapshot.TryGetProperty("skipped", out _))
            {
                return JsonSerializer.Serialize(new
                {
                    success = false,
                    status = "unverified",
                    idempotencyKey,
                    cartId,
                    replayed,
                    rowVersion,
                    cartStatus,
                    cart,
                    added,
                    skipped,
                    summary,
                    message = ReadString(envelope, "message").Length > 0
                        ? ReadString(envelope, "message")
                        : "نتیجه ثبت سبد قطعی نیست؛ کالای خاصی به\u200Cعنوان علت رد نشده است."
                }, AssistantJson.Web);
            }

            return JsonSerializer.Serialize(new
            {
                success,
                cartId,
                replayed,
                rowVersion,
                cartStatus,
                cart,
                idempotencyKey,
                added,
                skipped,
                summary
            }, AssistantJson.Web);
        }
        catch (JsonException)
        {
            return JsonSerializer.Serialize(new
            {
                success = false,
                status = "unverified",
                idempotencyKey,
                added = Array.Empty<CartOutcomeLine>(),
                skipped = preRejected,
                message = "نتیجه ثبت سبد قابل تأیید نیست."
            }, AssistantJson.Web);
        }
    }

    private static CartOutcomeLine ToOutcomeLine(
        PreparedLine line,
        int addedQuantity,
        string? reasonCode,
        string status) =>
        new(
            line.ProductId,
            line.Name,
            AssistantCartQuantity.UnitLabel(line.Unit),
            line.RequestedAmount,
            line.BaseQuantity,
            addedQuantity,
            reasonCode,
            status);

    private static JsonElement UnwrapOrderingSnapshot(JsonElement root)
    {
        if (root.TryGetProperty("result", out JsonElement nested) && nested.ValueKind == JsonValueKind.Object)
        {
            return nested;
        }

        return root;
    }

    private static void ReadEmbeddedCartSnapshot(JsonElement snapshot, out string cartStatus)
    {
        cartStatus = "missing";
        if (!snapshot.TryGetProperty("cart", out JsonElement cart) || cart.ValueKind != JsonValueKind.Object)
        {
            return;
        }

        Result<IReadOnlyList<CartLineQuantity>> parsed = ParseCartSnapshot(cart.GetRawText());
        cartStatus = parsed.IsSuccess ? "from_response" : "incomplete";
    }

    private static Dictionary<Guid, int> ReadLineQuantities(JsonElement root, string property)
    {
        var map = new Dictionary<Guid, int>();
        if (!root.TryGetProperty(property, out JsonElement array) || array.ValueKind != JsonValueKind.Array)
        {
            return map;
        }

        foreach (JsonElement item in array.EnumerateArray())
        {
            if (!TryReadGuid(item, out Guid productId, "productId", "ProductId"))
            {
                continue;
            }

            int quantity = ReadInt(item, "quantity")
                ?? ReadInt(item, "Quantity")
                ?? 0;
            map[productId] = quantity;
        }

        return map;
    }

    private static Dictionary<Guid, string> ReadSkipReasons(JsonElement root, string property)
    {
        var map = new Dictionary<Guid, string>();
        if (!root.TryGetProperty(property, out JsonElement array) || array.ValueKind != JsonValueKind.Array)
        {
            return map;
        }

        foreach (JsonElement item in array.EnumerateArray())
        {
            if (!TryReadGuid(item, out Guid productId, "productId", "ProductId"))
            {
                continue;
            }

            string reason = ReadString(item, "reasonCode");
            if (string.IsNullOrWhiteSpace(reason))
            {
                reason = ReadString(item, "reason");
            }

            if (string.IsNullOrWhiteSpace(reason))
            {
                reason = ReadString(item, "ReasonCode");
            }

            map[productId] = reason;
        }

        return map;
    }

    private static Guid? ReadGuidProperty(JsonElement root, string name)
    {
        if (!TryReadGuid(root, out Guid id, name))
        {
            return null;
        }

        return id;
    }

    private static bool ReadBoolAny(JsonElement root, string name)
    {
        if (!root.TryGetProperty(name, out JsonElement value))
        {
            return false;
        }

        if (value.ValueKind == JsonValueKind.True)
        {
            return true;
        }

        return value.ValueKind == JsonValueKind.String
            && bool.TryParse(value.GetString(), out bool parsed)
            && parsed;
    }

    private static bool LooksLikeUncertainTransport(JsonElement root)
    {
        string combined = $"{ReadString(root, "message")} {ReadString(root, "detail")}";
        return combined.Contains("timeout", StringComparison.OrdinalIgnoreCase)
            || combined.Contains("request_timeout", StringComparison.OrdinalIgnoreCase)
            || combined.Contains("network_error", StringComparison.OrdinalIgnoreCase)
            || combined.Contains("نامطمئن", StringComparison.Ordinal)
            || combined.Contains("نامشخص", StringComparison.Ordinal);
    }

    private static async Task<Result<IReadOnlyList<PreparedLine>>> PrepareLinesAsync(
        ICatalogQueryApi catalog,
        IPricingQueryApi pricing,
        AssistantToolScope scope,
        IReadOnlyList<(Guid ProductId, decimal Amount, AssistantQuantityUnit Unit)> requests,
        bool enforceShownList,
        CancellationToken cancellationToken)
    {
        Result<(IReadOnlyList<PreparedLine> Lines, int PricingCalls)> detailed = await PrepareLinesDetailedAsync(
            catalog,
            pricing,
            scope,
            requests,
            enforceShownList,
            cancellationToken);
        return detailed.IsFailure
            ? Result.Failure<IReadOnlyList<PreparedLine>>(detailed.Error)
            : Result.Success(detailed.Value.Lines);
    }

    private static async Task<Result<(IReadOnlyList<PreparedLine> Lines, int PricingCalls)>> PrepareLinesDetailedAsync(
        ICatalogQueryApi catalog,
        IPricingQueryApi pricing,
        AssistantToolScope scope,
        IReadOnlyList<(Guid ProductId, decimal Amount, AssistantQuantityUnit Unit)> requests,
        bool enforceShownList,
        CancellationToken cancellationToken)
    {
        if (requests.Count == 0)
        {
            return Result.Failure<(IReadOnlyList<PreparedLine>, int)>(AssistantErrors.Invalid);
        }

        HashSet<Guid>? shown = scope.ShownProductIds is { Count: > 0 }
            ? [.. scope.ShownProductIds]
            : null;

        Result<IReadOnlyDictionary<Guid, AssistantProductPackaging>> packaging =
            await AssistantCatalogQueries.GetPackagingAsync(
                catalog,
                scope.CustomerId,
                scope.StoreId,
                scope.UserId,
                [.. requests.Select(item => item.ProductId)],
                cancellationToken);
        if (packaging.IsFailure)
        {
            return Result.Failure<(IReadOnlyList<PreparedLine>, int)>(packaging.Error);
        }

        var converted = new List<(Guid ProductId, string Name, AssistantQuantityUnit Unit, decimal Amount, int BaseQuantity, string? Reject)>();
        foreach ((Guid ProductId, decimal Amount, AssistantQuantityUnit Unit) request in requests)
        {
            packaging.Value.TryGetValue(request.ProductId, out AssistantProductPackaging? pack);
            string name = pack?.Name ?? request.ProductId.ToString("D");
            if (enforceShownList && shown is not null && !shown.Contains(request.ProductId))
            {
                converted.Add((request.ProductId, name, request.Unit, request.Amount, 0, "not_in_shown_list"));
                continue;
            }

            if (pack is null)
            {
                converted.Add((request.ProductId, name, request.Unit, request.Amount, 0, "product_not_found"));
                continue;
            }

            decimal amount = request.Amount;
            AssistantQuantityUnit unit = request.Unit;
            if (amount <= 0)
            {
                int first = AssistantCartQuantity.FirstValidOrderQuantity(pack.MinOrderQuantity, pack.PackSize);
                if (first <= 0)
                {
                    converted.Add((request.ProductId, name, unit, amount, 0, "quantity_unresolved"));
                    continue;
                }

                amount = first;
                unit = AssistantQuantityUnit.Piece;
            }

            Result<int> baseQuantity = AssistantCartQuantity.ToBaseQuantity(
                amount,
                unit,
                pack.PiecesPerCarton,
                pack.PiecesPerBox,
                pack.PiecesPerPackage);
            if (baseQuantity.IsFailure)
            {
                converted.Add((request.ProductId, name, unit, amount, 0, baseQuantity.Error.Code));
                continue;
            }

            Result packOk = AssistantCartQuantity.EnsurePackCompatible(baseQuantity.Value, pack.PackSize);
            if (packOk.IsFailure)
            {
                converted.Add((request.ProductId, name, unit, amount, baseQuantity.Value, packOk.Error.Code));
                continue;
            }

            Result bounds = AssistantCartQuantity.EnsureOrderQuantityBounds(
                baseQuantity.Value,
                pack.MinOrderQuantity,
                pack.MaxOrderQuantity,
                pack.PackSize);
            if (bounds.IsFailure)
            {
                converted.Add((request.ProductId, name, unit, amount, baseQuantity.Value, bounds.Error.Code));
                continue;
            }

            converted.Add((request.ProductId, name, unit, amount, baseQuantity.Value, null));
        }

        (Guid ProductId, int Quantity)[] offerLines =
        [
            .. converted.Where(item => item.Reject is null).Select(item => (item.ProductId, item.BaseQuantity))
        ];
        IReadOnlyList<AssistantResolvedOffer> offers = offerLines.Length == 0
            ? []
            : await AssistantPricingQueries.ResolveOffersAsync(
                pricing,
                scope.Bearer,
                scope.CustomerId,
                scope.StoreId,
                scope.UserId,
                offerLines,
                cancellationToken);
        var offerById = offers.ToDictionary(item => item.ProductId);

        var result = new List<PreparedLine>();
        foreach ((Guid ProductId, string Name, AssistantQuantityUnit Unit, decimal Amount, int BaseQuantity, string? Reject) item in converted)
        {
            if (item.Reject is not null)
            {
                result.Add(new PreparedLine(
                    item.ProductId,
                    item.Name,
                    item.Unit,
                    item.Amount,
                    item.BaseQuantity,
                    null,
                    null,
                    item.Reject));
                continue;
            }

            if (!offerById.TryGetValue(item.ProductId, out AssistantResolvedOffer? offer)
                || !string.IsNullOrWhiteSpace(offer.SkipReason)
                || offer.VendorBranchId is null)
            {
                result.Add(new PreparedLine(
                    item.ProductId,
                    item.Name,
                    item.Unit,
                    item.Amount,
                    item.BaseQuantity,
                    offer?.VendorBranchId,
                    offer?.VendorProductId,
                    offer?.SkipReason ?? "offer_unavailable"));
                continue;
            }

            result.Add(new PreparedLine(
                item.ProductId,
                item.Name,
                item.Unit,
                item.Amount,
                item.BaseQuantity,
                offer.VendorBranchId,
                offer.VendorProductId,
                null));
        }

        int pricingCalls = offerLines.Length == 0 ? 0 : 1;
        return (result, pricingCalls);
    }

    private static async Task<Result<IReadOnlyList<CartLineQuantity>>> LoadCartSnapshotAsync(
        IOrderingCartApi ordering,
        AssistantToolScope scope,
        CancellationToken cancellationToken)
    {
        Result<string> cart = await AssistantOrderingQueries.GetCartAsync(
            ordering,
            scope.Bearer,
            scope.UserId,
            scope.CustomerId,
            scope.StoreId,
            cancellationToken);
        if (cart.IsFailure)
        {
            return Result.Failure<IReadOnlyList<CartLineQuantity>>(cart.Error);
        }

        return ParseCartSnapshot(cart.Value);
    }

    internal static Result<IReadOnlyList<CartLineQuantity>> ParseCartSnapshot(string payload)
    {
        try
        {
            using var document = JsonDocument.Parse(payload);
            JsonElement root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object)
            {
                return Result.Failure<IReadOnlyList<CartLineQuantity>>(AssistantErrors.Invalid);
            }

            if (root.TryGetProperty("success", out JsonElement success)
                && success.ValueKind == JsonValueKind.False)
            {
                return Result.Failure<IReadOnlyList<CartLineQuantity>>(Error.Problem(
                    ReadString(root, "error").Length > 0 ? ReadString(root, "error") : AssistantErrors.Invalid.Code,
                    ReadString(root, "detail").Length > 0 ? ReadString(root, "detail") : AssistantErrors.Invalid.Description));
            }

            bool hasBranchesProperty = root.TryGetProperty("vendorBranches", out JsonElement branches)
                || root.TryGetProperty("VendorBranches", out branches);
            if (hasBranchesProperty)
            {
                if (branches.ValueKind != JsonValueKind.Array)
                {
                    return Result.Failure<IReadOnlyList<CartLineQuantity>>(AssistantErrors.Invalid);
                }

                var branched = new List<CartLineQuantity>();
                foreach (JsonElement branch in branches.EnumerateArray())
                {
                    if (branch.ValueKind != JsonValueKind.Object)
                    {
                        return Result.Failure<IReadOnlyList<CartLineQuantity>>(AssistantErrors.Invalid);
                    }

                    Guid? branchId = null;
                    if (TryReadGuid(branch, out Guid id, "vendorBranchId", "VendorBranchId"))
                    {
                        branchId = id;
                    }

                    Result appended = AppendCartItems(branch, branchId, branched, itemsRequired: true);
                    if (appended.IsFailure)
                    {
                        return Result.Failure<IReadOnlyList<CartLineQuantity>>(appended.Error);
                    }
                }

                return branched;
            }

            if (!root.TryGetProperty("items", out JsonElement flatItems)
                && !root.TryGetProperty("Items", out flatItems))
            {
                return Result.Failure<IReadOnlyList<CartLineQuantity>>(AssistantErrors.Invalid);
            }

            if (flatItems.ValueKind != JsonValueKind.Array)
            {
                return Result.Failure<IReadOnlyList<CartLineQuantity>>(AssistantErrors.Invalid);
            }

            var flat = new List<CartLineQuantity>();
            Result flatAppended = AppendCartItems(root, vendorBranchId: null, flat, itemsRequired: true);
            return flatAppended.IsFailure
                ? Result.Failure<IReadOnlyList<CartLineQuantity>>(flatAppended.Error)
                : flat;
        }
        catch (JsonException)
        {
            return Result.Failure<IReadOnlyList<CartLineQuantity>>(AssistantErrors.Invalid);
        }
        catch (InvalidOperationException)
        {
            return Result.Failure<IReadOnlyList<CartLineQuantity>>(AssistantErrors.Invalid);
        }
    }

    private static Result AppendCartItems(
        JsonElement parent,
        Guid? vendorBranchId,
        List<CartLineQuantity> lines,
        bool itemsRequired)
    {
        if (!parent.TryGetProperty("items", out JsonElement items)
            && !parent.TryGetProperty("Items", out items))
        {
            return itemsRequired
                ? Result.Failure(AssistantErrors.Invalid)
                : Result.Success();
        }

        if (items.ValueKind != JsonValueKind.Array)
        {
            return Result.Failure(AssistantErrors.Invalid);
        }

        foreach (JsonElement item in items.EnumerateArray())
        {
            if (!TryReadCartProductId(item, out Guid productId))
            {
                return Result.Failure(AssistantErrors.Invalid);
            }

            Guid? vendorProductId = null;
            if (TryReadGuid(item, out Guid vendorProduct, "vendorProductId", "VendorProductId"))
            {
                vendorProductId = vendorProduct;
            }

            int? quantity = ReadInt(item, "quantity") ?? ReadInt(item, "Quantity");
            if (quantity is null || quantity < 0)
            {
                return Result.Failure(AssistantErrors.Invalid);
            }

            lines.Add(new CartLineQuantity(productId, vendorProductId, vendorBranchId, quantity.Value));
        }

        return Result.Success();
    }

    private static bool TryReadCartProductId(JsonElement item, out Guid productId)
    {
        if (TryReadGuid(item, out productId, "productId", "ProductId"))
        {
            return true;
        }

        if (item.TryGetProperty("product", out JsonElement product)
            || item.TryGetProperty("Product", out product))
        {
            return TryReadGuid(product, out productId, "id", "Id");
        }

        productId = Guid.Empty;
        return false;
    }

    internal static int ReadExistingCartQuantity(
        IReadOnlyList<CartLineQuantity> cartLines,
        PreparedLine line)
    {
        int total = 0;
        foreach (CartLineQuantity cartLine in cartLines)
        {
            if (!MatchesCartLine(cartLine, line))
            {
                continue;
            }

            total += cartLine.Quantity;
        }

        return total;
    }

    private static bool MatchesCartLine(CartLineQuantity cartLine, PreparedLine line)
    {
        if (line.VendorProductId is Guid offerVendorProduct
            && cartLine.VendorProductId is Guid cartVendorProduct)
        {
            if (offerVendorProduct != cartVendorProduct)
            {
                return false;
            }

            return line.VendorBranchId is null
                || cartLine.VendorBranchId is null
                || cartLine.VendorBranchId == line.VendorBranchId;
        }

        if (cartLine.ProductId != line.ProductId)
        {
            return false;
        }

        if (line.VendorBranchId is Guid offerBranch && cartLine.VendorBranchId is Guid cartBranch)
        {
            return offerBranch == cartBranch;
        }

        return true;
    }

    private static async Task<IReadOnlyDictionary<(Guid VendorBranchId, Guid ProductId), Result<decimal>>> LoadBranchAvailabilityAsync(
        IAssistantHttpGateway http,
        AssistantToolScope scope,
        IReadOnlyList<PreparedLine> lines,
        CancellationToken cancellationToken)
    {
        (IReadOnlyDictionary<(Guid VendorBranchId, Guid ProductId), Result<decimal>> StockByKey, int _) detailed =
            await LoadBranchAvailabilityDetailedAsync(http, scope, lines, cancellationToken);
        return detailed.StockByKey;
    }

    private static async Task<(IReadOnlyDictionary<(Guid VendorBranchId, Guid ProductId), Result<decimal>> StockByKey, int AvailabilityPosts)> LoadBranchAvailabilityDetailedAsync(
        IAssistantHttpGateway http,
        AssistantToolScope scope,
        IReadOnlyList<PreparedLine> lines,
        CancellationToken cancellationToken)
    {
        var inventoryWatch = System.Diagnostics.Stopwatch.StartNew();
        var result = new Dictionary<(Guid VendorBranchId, Guid ProductId), Result<decimal>>();
        int posts = 0;
        foreach (IGrouping<Guid, PreparedLine> group in lines
                     .Where(line => line.VendorBranchId is Guid branch && branch != Guid.Empty)
                     .GroupBy(line => line.VendorBranchId!.Value))
        {
            Guid[] productIds = [.. group.Select(line => line.ProductId).Distinct()];
            AssistantRequestCache? cache = AssistantRequestCache.Current;
            var missing = new List<Guid>(productIds.Length);
            foreach (Guid productId in productIds)
            {
                if (cache is not null && cache.TryGetStock(group.Key, productId, out decimal cached))
                {
                    result[(group.Key, productId)] = cached;
                    continue;
                }

                missing.Add(productId);
            }

            for (int offset = 0; offset < missing.Count; offset += AvailabilityBatchLimit)
            {
                Guid[] batch = missing.Skip(offset).Take(AvailabilityBatchLimit).ToArray();
                cache?.IncrementAvailabilityCalls();
                await FillAvailabilityBatchAsync(
                    http,
                    scope,
                    group.Key,
                    batch,
                    result,
                    cancellationToken);
                posts++;
                foreach (Guid productId in batch)
                {
                    if (result.TryGetValue((group.Key, productId), out Result<decimal> stock) && stock.IsSuccess)
                    {
                        cache?.RememberStock(group.Key, productId, stock.Value);
                    }
                }
            }
        }

        inventoryWatch.Stop();
        AssistantRequestCache.Current?.NoteStage("assistant.inventory.check", inventoryWatch.ElapsedMilliseconds);
        return (result, posts);
    }

    private static async Task FillAvailabilityBatchAsync(
        IAssistantHttpGateway http,
        AssistantToolScope scope,
        Guid vendorBranchId,
        IReadOnlyList<Guid> productIds,
        Dictionary<(Guid VendorBranchId, Guid ProductId), Result<decimal>> target,
        CancellationToken cancellationToken)
    {
        string body = JsonSerializer.Serialize(
            new
            {
                storeId = scope.StoreId,
                productIds,
                vendorBranchId
            },
            AssistantJson.Web);
        Result<string> payload = await http.SendAsync(
            "Assistant.Inventory",
            "POST",
            "v1/inventory/assistant/customer/products/availability",
            scope.Bearer,
            body,
            cancellationToken);
        if (payload.IsFailure)
        {
            foreach (Guid productId in productIds)
            {
                target[(vendorBranchId, productId)] = Result.Failure<decimal>(payload.Error);
            }

            return;
        }

        try
        {
            using var document = JsonDocument.Parse(payload.Value);
            JsonElement root = document.RootElement;
            if (!root.TryGetProperty("items", out JsonElement items) || items.ValueKind != JsonValueKind.Array)
            {
                foreach (Guid productId in productIds)
                {
                    target[(vendorBranchId, productId)] = Result.Failure<decimal>(AssistantErrors.Invalid);
                }

                return;
            }

            var found = new Dictionary<Guid, decimal>();
            foreach (JsonElement item in items.EnumerateArray())
            {
                if (!TryReadGuid(item, out Guid productId, "productId", "ProductId"))
                {
                    continue;
                }

                if (item.TryGetProperty("available", out JsonElement available)
                    && available.TryGetDecimal(out decimal amount))
                {
                    found[productId] = amount;
                }
            }

            foreach (Guid productId in productIds)
            {
                target[(vendorBranchId, productId)] = found.TryGetValue(productId, out decimal amount)
                    ? amount
                    : Result.Failure<decimal>(AssistantErrors.Invalid);
            }
        }
        catch (JsonException)
        {
            foreach (Guid productId in productIds)
            {
                target[(vendorBranchId, productId)] = Result.Failure<decimal>(AssistantErrors.Invalid);
            }
        }
    }

    private static Result<decimal> ResolveStock(
        IReadOnlyDictionary<(Guid VendorBranchId, Guid ProductId), Result<decimal>> stockByKey,
        PreparedLine line)
    {
        if (line.VendorBranchId is not Guid branch || branch == Guid.Empty)
        {
            return Result.Failure<decimal>(AssistantErrors.Invalid);
        }

        if (stockByKey.TryGetValue((branch, line.ProductId), out Result<decimal> stock))
        {
            return stock;
        }

        return Result.Failure<decimal>(AssistantErrors.Invalid);
    }

    internal static Guid[] ReadProductIds(JsonElement root)
    {
        var ids = new List<Guid>();
        if ((root.TryGetProperty("product_ids", out JsonElement array) || root.TryGetProperty("productIds", out array))
            && array.ValueKind == JsonValueKind.Array)
        {
            foreach (JsonElement item in array.EnumerateArray())
            {
                if (item.ValueKind == JsonValueKind.String && Guid.TryParse(item.GetString(), out Guid id))
                {
                    ids.Add(id);
                }
            }
        }

        if (TryReadGuid(root, out Guid single, "product_id", "productId"))
        {
            ids.Add(single);
        }

        return [.. ids.Distinct()];
    }

    internal static bool TryReadGuid(JsonElement root, out Guid id, params string[] names)
    {
        foreach (string name in names)
        {
            if (!root.TryGetProperty(name, out JsonElement value))
            {
                continue;
            }

            if (value.ValueKind == JsonValueKind.String && Guid.TryParse(value.GetString(), out id))
            {
                return true;
            }
        }

        id = Guid.Empty;
        return false;
    }

    private static string? ReadRowVersion(string json)
    {
        try
        {
            using var document = JsonDocument.Parse(json);
            string version = ReadString(document.RootElement, "rowVersion");
            if (version.Length == 0)
            {
                version = ReadString(document.RootElement, "cartRowVersion");
            }

            return version.Length == 0 ? null : version;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    internal static string ReadString(JsonElement root, string name) =>
        root.TryGetProperty(name, out JsonElement value) && value.ValueKind == JsonValueKind.String
            ? value.GetString() ?? string.Empty
            : string.Empty;

    internal static decimal ReadDecimal(JsonElement root, string name, decimal fallback)
    {
        if (!root.TryGetProperty(name, out JsonElement value))
        {
            return fallback;
        }

        return value.TryGetDecimal(out decimal number) ? number : fallback;
    }

    internal static int? ReadInt(JsonElement root, string name)
    {
        if (!root.TryGetProperty(name, out JsonElement value))
        {
            return null;
        }

        if (value.ValueKind == JsonValueKind.Number && value.TryGetInt32(out int number))
        {
            return number;
        }

        if (value.ValueKind == JsonValueKind.String
            && int.TryParse(value.GetString(), out int parsed))
        {
            return parsed;
        }

        return null;
    }

    internal static bool ReadBool(JsonElement root, string name) =>
        root.TryGetProperty(name, out JsonElement value) && value.ValueKind == JsonValueKind.True;
}
