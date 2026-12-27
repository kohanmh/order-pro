using System.Text.Json;
using MediatR;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Assistant.Application.Abstractions.Catalog;
using OrderPro.Modules.Assistant.Application.Abstractions.Data;
using OrderPro.Modules.Assistant.Application.Abstractions.Http;
using OrderPro.Modules.Assistant.Application.Finance;
using OrderPro.Modules.Finance.PublicApi;
using OrderPro.Modules.Assistant.Application.Abstractions.Safety;
using OrderPro.Modules.Assistant.Application.Abstractions.Tools;
using OrderPro.Modules.Assistant.Application.Assistant;
using OrderPro.Modules.Assistant.Application.Checkout.Commands.CheckoutProxy;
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

internal sealed class AssistantToolRegistry(
    ICatalogApi catalog,
    IPricingApi pricing,
    IEngagementApi engagement,
    ICustomerApi customers,
    IOrderingCartApi ordering,
    AssistantPurchaseHistoryCache purchaseHistory,
    IFinanceApi finance,
    IAssistantHttpGateway http,
    IAssistantRepository store,
    IUnitOfWork unitOfWork,
    ISender sender,
    IAssistantOutbound outbound,
    AssistantRuntimeOptions? runtimeOptions = null) : IAssistantToolRegistry
{
    private readonly AssistantRuntimeOptions _runtime = runtimeOptions ?? new AssistantRuntimeOptions();

    private static readonly HashSet<string> Known = new(StringComparer.OrdinalIgnoreCase)
    {
        "search_products", "browse_catalog", "get_product_prices", "get_cart", "add_to_cart", "remove_from_cart",
        "get_recent_orders", "get_order_items", "get_order_status", "reorder_to_cart",
        "get_typical_basket", "get_neighbourhood_basket", "fill_cart_from_history",
        "fill_shelf_from_filters", "suggest_promoted_repeats", "get_wallet_and_credit",
        "get_cart_discount_hints", "get_cart_discount_suggestions", "propose_customer_memory", "get_sales_policy_summary",
        "detect_sales_opportunities", "list_personalized_offers", "generate_personalized_offers",
        "apply_personalized_offer", "reject_personalized_offer", "preview_checkout",
        "get_visit_plan", "complete_visit_mission", "check_availability", "suggest_substitutes",
        "list_incoming_stock", "get_credit_terms", "request_credit_offer", "schedule_visit_followup",
        "get_daily_briefing", "get_scheduled_visit", "apply_visit_draft_to_cart", "complete_scheduled_visit"
    };

    private static readonly HashSet<string> Mutating = new(StringComparer.OrdinalIgnoreCase)
    {
        "add_to_cart", "remove_from_cart", "reorder_to_cart", "fill_cart_from_history",
        "fill_shelf_from_filters", "propose_customer_memory", "apply_personalized_offer",
        "reject_personalized_offer", "complete_visit_mission", "request_credit_offer",
        "schedule_visit_followup", "apply_visit_draft_to_cart", "complete_scheduled_visit",
        "generate_personalized_offers", "detect_sales_opportunities"
    };

    public IReadOnlyList<object> Schemas { get; } =
    [
        Schema("search_products", "Search catalog for purchasable options only. Splits multi-item requests (queries[] or comma/و). Each item has price, orderabilityStatus, group, suggestionReason. Raw stock quantities are never returned. Prefer one call per customer request.",
            Param(("query", "string"), ("queries", "array"), ("brand", "string"), ("category_slug", "string"), ("on_promotion_only", "boolean"), ("prefer_discount", "boolean"), ("limit", "integer")), "query"),
        Schema("browse_catalog", "Same as search_products for category/brand browsing. Returns purchasable priced options only.",
            Param(("query", "string"), ("queries", "array"), ("brand", "string"), ("category_slug", "string"), ("on_promotion_only", "boolean"), ("prefer_discount", "boolean"), ("limit", "integer"))),
        Schema("get_product_prices", "Resolve shop sell prices for catalog product_ids from search_products. Use this when you already have ids and need prices. Returns price, currency, vendorProductId, skipReason.",
            PriceParams(), "product_ids"),
        Schema("get_cart", "Read current cart lines and totals.", Param()),
        Schema("get_order_items", "Lines of one order with qty and unit price.", Param(("order_number", "string")), "order_number"),
        Schema("get_neighbourhood_basket", "Popular products from the same customer's other stores that are accessible to the current actor.", Param(("scope", "string")), "scope"),
        Schema("get_typical_basket", "Typical basket for this store. Optional periodDays (1-3660) limits lookback. Cancelled/rejected orders are excluded. Does not mutate the cart.", Param(("period", "string"), ("periodDays", "integer"))),
        Schema("suggest_promoted_repeats", "Usual products that currently have a promotion.", Param(("period", "string"), ("periodDays", "integer"))),
        Schema("fill_cart_from_history", "Fill the live cart from typical purchase history.", Param(("period", "string"), ("periodDays", "integer"))),
        Schema("reorder_to_cart", "Add lines of a past order to the cart.", Param(("order_number", "string")), "order_number"),
        Schema("add_to_cart", "Add catalog products to the live cart. Use product_id from the latest suggestion list, or from_shown_list=true to add every orderable item in that list. quantity is the amount; unit is piece (عدد) or carton (کارتن) and is converted with Catalog pack size. only_available=true adds only lines that pass stock for the final quantity. After this, stop tools and report the Persian per-line summary.", Param(("product_id", "string"), ("product_query", "string"), ("barcode", "string"), ("quantity", "number"), ("unit", "string"), ("only_available", "boolean"), ("from_shown_list", "boolean")), "quantity"),
        Schema("remove_from_cart", "Remove a catalog product from the live cart. product_id from search_products or get_cart. After this, stop tools and report the result.", Param(("product_id", "string")), "product_id"),
        Schema("get_recent_orders", "Recent orders: number, status, amount.", Param()),
        Schema("get_wallet_and_credit", "Wallet balance and remaining credit.", Param()),
        Schema("get_cart_discount_hints", "Near-miss discount opportunities for the current cart (Engagement hints).", Param()),
        Schema("get_cart_discount_suggestions", "Validated next-tier and high-discount cart suggestions from Ordering (cap 10). Requires cart_id from get_cart. Pass vendor_branch_id when the customer asks about one branch.", Param(("cart_id", "string"), ("vendor_branch_id", "string")), "cart_id"),
        Schema("propose_customer_memory", "Propose a durable customer preference memory.", Param(("category", "string"), ("value", "string")), "category", "value"),
        Schema("get_sales_policy_summary", "Active sales policy summary.", Param()),
        Schema("detect_sales_opportunities", "Detect and persist missing replenishment opportunities from this store's purchase history.", Param()),
        Schema("list_personalized_offers", "List active personalized offers.", Param()),
        Schema("generate_personalized_offers", "Generate/refresh personalized offers.", Param()),
        Schema("apply_personalized_offer", "Apply a personalized offer to the cart.", Param(("offer_id", "string")), "offer_id"),
        Schema("reject_personalized_offer", "Reject a personalized offer.", Param(("offer_id", "string")), "offer_id"),
        Schema("preview_checkout", "Checkout preview for one vendor branch. Pass vendor_branch_id when the cart has more than one branch. Other branches stay in the cart. Raw stock quantities are never returned.", Param(("vendor_id", "string"), ("vendor_branch_id", "string"))),
        Schema("get_order_status", "Status of one store-scoped order.", Param(("order_number", "string")), "order_number"),
        Schema("get_visit_plan", "Today visit missions.", Param()),
        Schema("complete_visit_mission", "Complete a FieldSales visit. outcome must be no_order, closed, owner_absent, or refused; ordered requires the checkout flow.", Param(("mission_id", "string"), ("outcome", "string")), "mission_id"),
        Schema("fill_shelf_from_filters", "Fill the cart from brand/category/promotion filters.",
            Param(("brand", "string"), ("category_slug", "string"), ("on_promotion_only", "boolean"), ("max_items", "integer"))),
        Schema("check_availability", "Store-scoped orderability for shown products. Pass product_id or product_ids, optional quantity and unit (piece|carton). Returns orderabilityStatus only (never raw stock). If a specific product is not orderable, purchasable substitutes may be included. Does not change the cart.", Param(("product_id", "string"), ("product_ids", "array"), ("quantity", "number"), ("unit", "string"))),
        Schema("suggest_substitutes", "Same-category/brand substitutes that are purchasable for this store. Prefer check_availability which may already attach substitutes.", Param(("product_id", "string"), ("limit", "integer")), "product_id"),
        Schema("list_incoming_stock", "Incoming stock / ETA.", Param(("product_id", "string"))),
        Schema("get_credit_terms", "Approved credit terms and remaining balance.", Param()),
        Schema("request_credit_offer", "Request a credit offer for manager approval.", Param(("terms_days", "integer"))),
        Schema("schedule_visit_followup", "Send a fixed SMS/Push follow-up template.", Param(("template_key", "string"))),
        Schema("get_daily_briefing", "Daily sales manager briefing.", Param()),
        Schema("get_scheduled_visit", "Active scheduled visit and draft cart.", Param()),
        Schema("apply_visit_draft_to_cart", "Apply scheduled visit draft lines to the live cart.", Param(("visit_id", "string"))),
        Schema("complete_scheduled_visit", "Close a scheduled visit.", Param(("visit_id", "string"), ("outcome", "string")))
    ];

    public bool IsKnown(string name) => Known.Contains(name);

    public bool IsMutating(string name) => Mutating.Contains(name);

    public async Task<Result<AssistantToolResult>> ExecuteAddProductsBatchAsync(
        IReadOnlyList<string> argumentsJson,
        AssistantToolScope scope,
        CancellationToken cancellationToken)
    {
        if (argumentsJson.Count is 0 or > 500)
        {
            return Result.Failure<AssistantToolResult>(AssistantErrors.Invalid);
        }

        try
        {
            var requests = new List<(Guid ProductId, decimal Amount, AssistantQuantityUnit Unit)>();
            bool onlyAvailable = false;
            foreach (string arguments in argumentsJson)
            {
                using var document = JsonDocument.Parse(
                    string.IsNullOrWhiteSpace(arguments) ? "{}" : arguments);
                JsonElement root = document.RootElement;
                onlyAvailable = onlyAvailable || AssistantCartPurchase.ReadBool(root, "only_available")
                    || AssistantCartPurchase.ReadBool(root, "onlyAvailable");
                bool fromShown = AssistantCartPurchase.ReadBool(root, "from_shown_list")
                    || AssistantCartPurchase.ReadBool(root, "fromShownList");
                if (!AssistantCartQuantity.TryParseUnit(ReadString(root, "unit"), out AssistantQuantityUnit unit))
                {
                    return Result.Failure<AssistantToolResult>(Error.Problem(
                        "Assistant.InvalidUnit",
                        "واحد باید عدد یا کارتن باشد."));
                }

                decimal amount = AssistantCartPurchase.ReadDecimal(root, "quantity", fallback: 0m);
                if (amount <= 0)
                {
                    return Result.Failure<AssistantToolResult>(Error.Problem(
                        "Assistant.InvalidQuantity",
                        "تعداد باید بزرگ\u200Cتر از صفر باشد."));
                }

                if (fromShown)
                {
                    IReadOnlyList<Guid> shown = scope.OrderableProductIds is { Count: > 0 }
                        ? scope.OrderableProductIds
                        : scope.ShownProductIds ?? [];
                    if (shown.Count == 0)
                    {
                        return Result.Failure<AssistantToolResult>(AssistantErrors.Invalid);
                    }

                    foreach (Guid shownId in shown.Where(id => id != Guid.Empty).Distinct())
                    {
                        requests.Add((shownId, amount, unit));
                    }

                    continue;
                }

                if (!TryReadGuid(root, out Guid productId, "product_id", "productId"))
                {
                    string query = ReadString(root, "product_query");
                    if (query.Length == 0)
                    {
                        query = ReadString(root, "barcode");
                    }

                    if (query.Length == 0)
                    {
                        return Result.Failure<AssistantToolResult>(AssistantErrors.Invalid);
                    }

                    Result<IReadOnlyList<AssistantProductHit>> matches = await AssistantCatalogQueries.SearchAsync(
                        catalog,
                        query,
                        2,
                        cancellationToken);
                    if (matches.IsFailure || matches.Value.Count != 1)
                    {
                        return Result.Failure<AssistantToolResult>(AssistantErrors.Invalid);
                    }

                    productId = matches.Value[0].ProductId;
                }

                requests.Add((productId, amount, unit));
            }

            Result<string> payload = await AssistantCartPurchase.AddPreparedAsync(
                catalog,
                pricing,
                ordering,
                http,
                requests,
                scope,
                scope.TurnId.ToString("N"),
                onlyAvailable,
                cancellationToken);
            if (payload.IsFailure)
            {
                return Result.Failure<AssistantToolResult>(payload.Error);
            }

            return new AssistantToolResult(
                "add_to_cart",
                JsonSerializer.Serialize(
                    new
                    {
                        lines = requests.Select(item => new
                        {
                            productId = item.ProductId,
                            quantity = item.Amount,
                            unit = AssistantCartQuantity.UnitLabel(item.Unit)
                        }),
                        onlyAvailable
                    },
                    AssistantJson.Web),
                AssistantStockPrivacy.Redact("add_to_cart", payload.Value),
                Mutating.Contains("add_to_cart"),
                ReadSuccess(payload.Value));
        }
        catch (JsonException)
        {
            return Result.Failure<AssistantToolResult>(AssistantErrors.Invalid);
        }
        catch (OverflowException)
        {
            return Result.Failure<AssistantToolResult>(AssistantErrors.Invalid);
        }
    }

    public async Task<Result<AssistantToolResult>> ExecuteAsync(
        string name,
        string argumentsJson,
        AssistantToolScope scope,
        CancellationToken cancellationToken)
    {
        if (!IsKnown(name))
        {
            return Result.Failure<AssistantToolResult>(AssistantErrors.UnknownTool);
        }

        using var document = JsonDocument.Parse(string.IsNullOrWhiteSpace(argumentsJson) ? "{}" : argumentsJson);
        JsonElement root = document.RootElement;
        string normalized = name.Trim().ToLowerInvariant();
        Result<string> payload = normalized switch
        {
            "search_products" or "browse_catalog" => await SearchCatalog(root, scope, cancellationToken),
            "get_product_prices" => await GetProductPrices(root, scope, cancellationToken),
            "get_cart" => await AssistantOrderingQueries.GetCartAsync(
                ordering, scope.Bearer, scope.UserId, scope.CustomerId, scope.StoreId, cancellationToken),
            "add_to_cart" => await AddToCart(root, scope, cancellationToken),
            "remove_from_cart" => await RemoveFromCart(root, scope, cancellationToken),
            "get_recent_orders" => await AssistantOrderingQueries.GetRecentOrdersAsync(
                ordering, scope.Bearer, scope.UserId, scope.CustomerId, scope.StoreId, 5, cancellationToken),
            "get_order_items" or "get_order_status" => await GetOrder(root, scope, cancellationToken),
            "reorder_to_cart" => await Reorder(root, scope, cancellationToken),
            "get_typical_basket" => await TypicalBasketJson(scope, root, cancellationToken),
            "get_neighbourhood_basket" => await NeighbourhoodBasketJson(scope, cancellationToken),
            "fill_cart_from_history" => await FillFromHistory(root, scope, cancellationToken),
            "fill_shelf_from_filters" => await FillShelf(root, scope, cancellationToken),
            "suggest_promoted_repeats" => await SuggestPromoted(root, scope, cancellationToken),
            "get_wallet_and_credit" => await AssistantFinanceQueries.GetWalletAndCreditAsync(
                finance,
                scope.CustomerId,
                scope.UserId,
                cancellationToken),
            "get_cart_discount_hints" => await DiscountHints(scope, cancellationToken),
            "get_cart_discount_suggestions" => await CartDiscountSuggestions(root, scope, cancellationToken),
            "propose_customer_memory" => await ProposeMemory(root, scope, cancellationToken),
            "get_sales_policy_summary" => await Get("Assistant.SalesAi", "v1/sales-ai/policies", scope.Bearer, cancellationToken),
            "detect_sales_opportunities" => await DetectOpportunities(scope, cancellationToken),
            "list_personalized_offers" => await Get(
                "Assistant.SalesAi",
                $"v1/sales-ai/offers?customerId={scope.CustomerId:D}&storeId={scope.StoreId:D}&page=1&pageSize=20",
                scope.Bearer,
                cancellationToken),
            "generate_personalized_offers" => await GenerateOffers(scope, cancellationToken),
            "apply_personalized_offer" => await OfferAction(root, scope, "apply", cancellationToken),
            "reject_personalized_offer" => await OfferAction(root, scope, "reject", cancellationToken),
            "preview_checkout" => await PreviewCheckout(root, scope, cancellationToken),
            "get_visit_plan" => await Get("Assistant.FieldSales", "v1/fieldsales/weekly-plans", scope.Bearer, cancellationToken),
            "complete_visit_mission" => await CompleteFieldSalesVisit(root, scope, cancellationToken),
            "check_availability" => await AssistantCartPurchase.CheckAvailabilityAsync(
                catalog, pricing, ordering, http, root, scope, cancellationToken, engagement, customers),
            "suggest_substitutes" => await SuggestSubstitutes(root, scope, cancellationToken),
            "list_incoming_stock" => await Incoming(root, scope, cancellationToken),
            "get_credit_terms" => await Get("Assistant.Finance", $"v1/finance/credit-accounts/{scope.CustomerId}", scope.Bearer, cancellationToken),
            "request_credit_offer" => await RequestCredit(root, scope, cancellationToken),
            "schedule_visit_followup" => await Followup(root, scope, cancellationToken),
            "get_daily_briefing" => await Get(
                "Assistant.SalesAi", "v1/sales-ai/briefings?page=1&pageSize=10", scope.Bearer, cancellationToken),
            "get_scheduled_visit" => await Get(
                "Assistant.SalesAi",
                $"v1/sales-ai/visits?customerId={scope.CustomerId:D}&storeId={scope.StoreId:D}&page=1&pageSize=10",
                scope.Bearer,
                cancellationToken),
            "apply_visit_draft_to_cart" => await ApplyVisitDraft(root, scope, cancellationToken),
            "complete_scheduled_visit" => await CompleteSalesAiVisit(root, scope, cancellationToken),
            _ => Result.Failure<string>(AssistantErrors.UnknownTool)
        };

        if (payload.IsFailure)
        {
            return Result.Failure<AssistantToolResult>(payload.Error);
        }

        payload = Result.Success(AssistantStockPrivacy.Redact(normalized, payload.Value));

        return new AssistantToolResult(
            normalized,
            argumentsJson,
            payload.Value,
            IsMutating(normalized),
            ReadSuccess(payload.Value));
    }

    private Task<Result<string>> SearchCatalog(JsonElement root, AssistantToolScope scope, CancellationToken cancellationToken) =>
        AssistantCatalogSuggest.SearchAsync(
            catalog,
            pricing,
            engagement,
            customers,
            ordering,
            purchaseHistory,
            http,
            root,
            scope,
            (client, path, bearer) => Get(client, path, bearer, cancellationToken),
            (brand, ct) => ResolveCatalogBrandAsync(brand, scope.Bearer, ct),
            _runtime.SuggestionSearchPages,
            _runtime.SuggestionSearchPageSize,
            _runtime.SuggestionPerGroupLimit,
            _runtime.RelatedStoreMinSample,
            cancellationToken,
            _runtime.SuggestionRankWeights);

    private async Task<Result<Guid?>> ResolveCatalogBrandAsync(
        string brand, string bearer, CancellationToken cancellationToken)
    {
        if (Guid.TryParse(brand, out Guid id) && id != Guid.Empty)
        {
            return Result.Success<Guid?>(id);
        }

        Result<string> response = await Get("Assistant.Catalog",
            $"v1/catalog/brands?page=1&pageSize=100&searchTerm={Uri.EscapeDataString(brand)}",
            bearer, cancellationToken);
        if (response.IsFailure)
        {
            return Result.Failure<Guid?>(response.Error);
        }

        try
        {
            using var document = JsonDocument.Parse(response.Value);
            if (document.RootElement.ValueKind == JsonValueKind.Object
                && document.RootElement.TryGetProperty("items", out JsonElement items)
                && items.ValueKind == JsonValueKind.Array)
            {
                foreach (JsonElement item in items.EnumerateArray())
                {
                    if (item.ValueKind == JsonValueKind.Object
                        && (string.Equals(ReadString(item, "slug"), brand, StringComparison.OrdinalIgnoreCase)
                            || string.Equals(ReadString(item, "name"), brand, StringComparison.OrdinalIgnoreCase))
                        && TryReadGuid(item, out id, "id"))
                    {
                        return Result.Success<Guid?>(id);
                    }
                }
            }
        }
        catch (JsonException)
        {
            return Result.Failure<Guid?>(AssistantErrors.Invalid);
        }

        return Result.Success<Guid?>(null);
    }

    private async Task<Result<string>> GetProductPrices(JsonElement root, AssistantToolScope scope, CancellationToken cancellationToken)
    {
        Guid[] ids = ReadGuidList(root, "product_ids", "productIds");
        if (ids.Length == 0 && TryReadGuid(root, out Guid productId, "product_id", "productId"))
        {
            ids = [productId];
        }

        if (ids.Length == 0)
        {
            return string.IsNullOrWhiteSpace(ReadString(root, "query"))
                ? Result.Failure<string>(AssistantErrors.Invalid)
                : await SearchCatalog(root, scope, cancellationToken);
        }

        string body = JsonSerializer.Serialize(new { productIds = ids }, AssistantJson.Web);
        Result<string> cards = await http.SendAsync(
            "Assistant.Catalog",
            "POST",
            $"v1/catalog/products/by-ids?customerId={scope.CustomerId}&storeId={scope.StoreId}",
            scope.Bearer,
            body,
            cancellationToken);
        List<AssistantProductHit> hits = [];
        if (cards.IsSuccess)
        {
            hits.AddRange(AssistantCatalogHits.Parse(cards.Value, ids.Length));
        }

        HashSet<Guid> present = [.. hits.Select(item => item.ProductId)];
        foreach (Guid id in ids)
        {
            if (!present.Contains(id))
            {
                hits.Add(new AssistantProductHit(id, string.Empty, null, null, true));
            }
        }

        return await SerializePriced(scope, hits, cancellationToken);
    }

    private async Task<Result<string>> SerializePriced(
        AssistantToolScope scope,
        IReadOnlyList<AssistantProductHit> hits,
        CancellationToken cancellationToken)
    {
        IReadOnlyList<AssistantProductHit> priced = await AssistantPricingQueries.ApplyOffersAsync(
            pricing,
            scope.Bearer,
            scope.CustomerId,
            scope.StoreId,
            scope.UserId,
            hits,
            cancellationToken);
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
        return JsonSerializer.Serialize(
            new
            {
                success = true,
                items = confirmed.Hits,
                diagnostics = new
                {
                    engagementCalls = confirmed.EngagementCalls,
                    catalogFactCalls = confirmed.CatalogFactCalls,
                    audienceCalls = confirmed.AudienceCalls
                }
            },
            AssistantJson.Web);
    }

    private async Task<Result<string>> AddToCart(JsonElement root, AssistantToolScope scope, CancellationToken cancellationToken)
    {
        if (!TryReadGuid(root, out Guid productId, "product_id", "productId"))
        {
            return Result.Failure<string>(AssistantErrors.Invalid);
        }

        if (!AssistantCartQuantity.TryParseUnit(ReadString(root, "unit"), out AssistantQuantityUnit unit))
        {
            return Result.Failure<string>(Error.Problem(
                "Assistant.InvalidUnit",
                "واحد باید عدد یا کارتن باشد."));
        }

        decimal amount = AssistantCartPurchase.ReadDecimal(root, "quantity", fallback: 0m);
        if (amount <= 0)
        {
            return Result.Failure<string>(Error.Problem(
                "Assistant.InvalidQuantity",
                "تعداد باید بزرگ\u200Cتر از صفر باشد."));
        }

        bool onlyAvailable = AssistantCartPurchase.ReadBool(root, "only_available")
            || AssistantCartPurchase.ReadBool(root, "onlyAvailable");
        return await AssistantCartPurchase.AddPreparedAsync(
            catalog,
            pricing,
            ordering,
            http,
            [(productId, amount, unit)],
            scope,
            $"{scope.TurnId:N}-{productId:N}",
            onlyAvailable,
            cancellationToken);
    }

    private async Task<Result<string>> RemoveFromCart(JsonElement root, AssistantToolScope scope, CancellationToken cancellationToken)
    {
        if (!TryReadGuid(root, out Guid productId, "product_id", "productId"))
        {
            return Result.Failure<string>(AssistantErrors.Invalid);
        }

        return await AssistantOrderingQueries.RemoveFromCartAsync(
            ordering,
            scope.Bearer,
            scope.UserId,
            scope.CustomerId,
            scope.StoreId,
            productId,
            cancellationToken);
    }

    private async Task<Result<string>> GetOrder(JsonElement root, AssistantToolScope scope, CancellationToken cancellationToken)
    {
        string number = ReadString(root, "order_number");
        if (Guid.TryParse(number, out Guid orderId))
        {
            return await ordering.GetOrderAsync(
                scope.UserId,
                orderId,
                scope.CustomerId,
                scope.StoreId,
                scope.Bearer,
                cancellationToken);
        }

        Result<string> list = await AssistantOrderingQueries.GetRecentOrdersAsync(
            ordering, scope.Bearer, scope.UserId, scope.CustomerId, scope.StoreId, 20, cancellationToken);
        if (list.IsFailure)
        {
            return list;
        }

        return JsonSerializer.Serialize(new { success = true, orderNumber = number, orders = JsonSerializer.Deserialize<JsonElement>(list.Value) });
    }

    private async Task<Result<string>> Reorder(JsonElement root, AssistantToolScope scope, CancellationToken cancellationToken)
    {
        string number = ReadString(root, "order_number");
        if (!Guid.TryParse(number, out Guid orderId))
        {
            return Result.Failure<string>(AssistantErrors.Invalid);
        }

        return await ordering.ReorderAsync(
            scope.UserId,
            orderId,
            scope.StoreId,
            scope.TurnId.ToString("N"),
            scope.Bearer,
            cancellationToken: cancellationToken);
    }

    private async Task<Result<string>> TypicalBasketJson(
        AssistantToolScope scope,
        JsonElement root,
        CancellationToken cancellationToken)
    {
        Result<IReadOnlyList<OrderingTypicalBasketLine>> basket = await purchaseHistory.GetTypicalBasketAsync(
            scope.UserId,
            scope.CustomerId,
            scope.StoreId,
            root.ValueKind == JsonValueKind.Object ? ReadOptionalPeriodDays(root) : null,
            cancellationToken);
        return basket.IsFailure
            ? Result.Failure<string>(basket.Error)
            : JsonSerializer.Serialize(basket.Value, AssistantJson.Web);
    }

    private async Task<Result<string>> NeighbourhoodBasketJson(
        AssistantToolScope scope,
        CancellationToken cancellationToken)
    {
        Result<OrderingNeighbourhoodBasket> basket = await purchaseHistory.GetNeighbourhoodBasketAsync(
            scope.UserId,
            scope.CustomerId,
            scope.StoreId,
            cancellationToken);
        return basket.IsFailure
            ? Result.Failure<string>(basket.Error)
            : JsonSerializer.Serialize(basket.Value, AssistantJson.Web);
    }

    private static int? ReadOptionalPeriodDays(JsonElement root)
    {
        if (root.TryGetProperty("periodDays", out JsonElement daysNode)
            && daysNode.TryGetInt32(out int days)
            && days > 0)
        {
            return Math.Clamp(days, 1, 3660);
        }

        string period = ReadString(root, "period");
        if (period.Length == 0)
        {
            return null;
        }

        // Accept "30d" / "90" style period hints from the model.
        string digits = new([.. period.Where(char.IsDigit)]);
        return int.TryParse(digits, out int parsed) && parsed > 0
            ? Math.Clamp(parsed, 1, 3660)
            : null;
    }

    private async Task<Result<string>> CartDiscountSuggestions(
        JsonElement root,
        AssistantToolScope scope,
        CancellationToken cancellationToken)
    {
        if (!TryReadGuid(root, out Guid cartId, "cart_id", "cartId") || cartId == Guid.Empty)
        {
            return Result.Failure<string>(AssistantErrors.Invalid);
        }

        Guid? vendorBranchId = TryReadGuid(root, out Guid branchId, "vendor_branch_id", "vendorBranchId")
            && branchId != Guid.Empty
            ? branchId
            : null;
        if (vendorBranchId is Guid requestedBranch)
        {
            Result<string> cart = await AssistantOrderingQueries.GetCartAsync(
                ordering,
                scope.Bearer,
                scope.UserId,
                scope.CustomerId,
                scope.StoreId,
                cancellationToken);
            if (cart.IsFailure
                || ReadCartBranches(cart.Value).All(branch => branch.VendorBranchId != requestedBranch))
            {
                return Result.Failure<string>(AssistantErrors.Invalid);
            }
        }

        Result<string> suggestions = await ordering.GetCartDiscountSuggestionsAsync(
            scope.UserId,
            cartId,
            scope.Bearer,
            vendorBranchId: vendorBranchId,
            cancellationToken: cancellationToken);
        return suggestions.IsFailure
            ? suggestions
            : Result.Success(AssistantDiscountSuggestionSummary.Summarize(suggestions.Value));
    }

    private async Task<Result<string>> FillFromHistory(
        JsonElement root,
        AssistantToolScope scope,
        CancellationToken cancellationToken)
    {
        Result<string> basket = await TypicalBasketJson(scope, root, cancellationToken);
        if (basket.IsFailure)
        {
            return basket;
        }

        (Guid ProductId, int Quantity)[] lines = [.. EnumerateProductIds(basket.Value).Select(id => (id, 1))];
        if (lines.Length == 0)
        {
            return JsonSerializer.Serialize(new { success = false, added_count = 0, source = basket.Value }, AssistantJson.Web);
        }

        Result<string> added = await AssistantOrderingQueries.AddProductsAsync(
            ordering,
            scope.Bearer,
            scope.UserId,
            scope.CustomerId,
            scope.StoreId,
            lines,
            scope.TurnId.ToString("N"),
            cancellationToken);
        return added.IsFailure
            ? Result.Failure<string>(added.Error)
            : JsonSerializer.Serialize(new { success = true, result = added.Value, source = basket.Value }, AssistantJson.Web);
    }

    private async Task<Result<string>> FillShelf(JsonElement root, AssistantToolScope scope, CancellationToken cancellationToken)
    {
        Result<string> catalogJson = await SearchCatalog(root, scope, cancellationToken);
        if (catalogJson.IsFailure)
        {
            return catalogJson;
        }

        int maxItems = Math.Clamp(ReadInt(root, "max_items", 8), 1, 24);
        (Guid ProductId, int Quantity)[] lines = [.. EnumerateProductIds(catalogJson.Value).Take(maxItems).Select(id => (id, 1))];
        if (lines.Length == 0)
        {
            return JsonSerializer.Serialize(new { success = false, added_count = 0 }, AssistantJson.Web);
        }

        Result<string> added = await AssistantOrderingQueries.AddProductsAsync(
            ordering,
            scope.Bearer,
            scope.UserId,
            scope.CustomerId,
            scope.StoreId,
            lines,
            scope.TurnId.ToString("N"),
            cancellationToken);
        return added.IsFailure
            ? Result.Failure<string>(added.Error)
            : JsonSerializer.Serialize(new { success = true, result = added.Value }, AssistantJson.Web);
    }

    private async Task<Result<string>> SuggestPromoted(
        JsonElement root,
        AssistantToolScope scope,
        CancellationToken cancellationToken)
    {
        Result<string> basket = await TypicalBasketJson(scope, root, cancellationToken);
        Result<string> promotions = await Get("Assistant.Engagement", "v1/engagement/promotions", scope.Bearer, cancellationToken);
        return JsonSerializer.Serialize(new
        {
            success = basket.IsSuccess && promotions.IsSuccess,
            typicalBasket = basket.IsSuccess ? basket.Value : basket.Error.Code,
            promotions = promotions.IsSuccess ? promotions.Value : promotions.Error.Code
        });
    }

    private async Task<Result<string>> DiscountHints(AssistantToolScope scope, CancellationToken cancellationToken)
    {
        Result<string> cart = await AssistantOrderingQueries.GetCartAsync(
            ordering,
            scope.Bearer,
            scope.UserId,
            scope.CustomerId,
            scope.StoreId,
            cancellationToken);
        long subtotal = 0;
        int quantity = 0;
        if (cart.IsSuccess)
        {
            using var document = JsonDocument.Parse(cart.Value);
            subtotal = ReadLong(document.RootElement, "subtotalMinorUnits", "subtotal", "total");
            quantity = ReadInt(document.RootElement, "quantity", 1);
        }

        return await Get(
            "Assistant.Engagement",
            $"v1/engagement/promotions/hints?subtotalMinorUnits={Math.Max(0, subtotal)}&quantity={Math.Max(0, quantity)}",
            scope.Bearer,
            cancellationToken);
    }

    private async Task<Result<string>> ProposeMemory(JsonElement root, AssistantToolScope scope, CancellationToken cancellationToken)
    {
        if (!TryParseCategory(ReadString(root, "category"), out MemoryCategory category))
        {
            return Result.Failure<string>(AssistantErrors.Invalid);
        }

        Result<CustomerMemory> created = CustomerMemory.Propose(
            scope.UserId,
            scope.CustomerId,
            scope.StoreId,
            category,
            ReadString(root, "value"),
            DateTime.UtcNow,
            scope.TurnId);
        if (created.IsFailure)
        {
            return Result.Failure<string>(created.Error);
        }

        store.AddMemory(created.Value);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return JsonSerializer.Serialize(new { success = true, memoryId = created.Value.Id, status = "Proposed" });
    }

    private async Task<Result<string>> GenerateOffers(
        AssistantToolScope scope,
        CancellationToken cancellationToken)
    {
        Result<string> opportunities = await Get(
            "Assistant.SalesAi",
            $"v1/sales-ai/opportunities?customerId={scope.CustomerId:D}&storeId={scope.StoreId:D}",
            scope.Bearer,
            cancellationToken);
        if (opportunities.IsFailure)
        {
            return opportunities;
        }

        Result<string> currentOffers = await Get(
            "Assistant.SalesAi",
            $"v1/sales-ai/offers?customerId={scope.CustomerId:D}&storeId={scope.StoreId:D}&page=1&pageSize=100",
            scope.Bearer,
            cancellationToken);
        HashSet<Guid> offeredProductIds = currentOffers.IsSuccess
            ? [.. EnumerateProductIds(currentOffers.Value)]
            : [];
        Guid[] productIds =
        [
            .. EnumerateProductIds(opportunities.Value)
                .Where(productId => !offeredProductIds.Contains(productId))
                .Take(5)
        ];
        var generated = new List<JsonElement>();
        foreach (Guid productId in productIds)
        {
            Result<string> created = await http.SendAsync(
                "Assistant.SalesAi",
                "POST",
                "v1/sales-ai/offers",
                scope.Bearer,
                JsonSerializer.Serialize(new
                {
                    customerId = scope.CustomerId,
                    storeId = scope.StoreId,
                    productId,
                    amount = 0,
                    suggestedQuantity = 1,
                    pitch = "assistant-generated",
                    reason = "sales-opportunity"
                }),
                cancellationToken);
            if (created.IsSuccess)
            {
                generated.Add(JsonSerializer.Deserialize<JsonElement>(created.Value));
            }
        }

        return JsonSerializer.Serialize(new
        {
            success = generated.Count > 0,
            generatedCount = generated.Count,
            offers = generated
        });
    }

    private async Task<Result<string>> DetectOpportunities(
        AssistantToolScope scope,
        CancellationToken cancellationToken)
    {
        Result<string> history = await TypicalBasketJson(scope, root: default, cancellationToken);
        if (history.IsFailure)
        {
            return history;
        }

        Result<string> current = await Get(
            "Assistant.SalesAi",
            $"v1/sales-ai/opportunities?customerId={scope.CustomerId:D}&storeId={scope.StoreId:D}",
            scope.Bearer,
            cancellationToken);
        if (current.IsFailure)
        {
            return current;
        }

        HashSet<Guid> existingProductIds = [.. EnumerateProductIds(current.Value)];
        Guid[] candidates =
        [
            .. EnumerateProductIds(history.Value)
                .Where(productId => !existingProductIds.Contains(productId))
                .Distinct()
                .Take(5)
        ];
        var detected = new List<Guid>();
        foreach (Guid productId in candidates)
        {
            Result<string> created = await http.SendAsync(
                "Assistant.SalesAi",
                "POST",
                "v1/sales-ai/opportunities",
                scope.Bearer,
                JsonSerializer.Serialize(new
                {
                    customerId = scope.CustomerId,
                    storeId = scope.StoreId,
                    productId,
                    title = "assistant-replenishment-opportunity",
                    score = 1m,
                    reason = "missing-from-current-replenishment-plan",
                    source = "assistant-history-detection",
                    opportunityType = "Replenish",
                    metadataJson = JsonSerializer.Serialize(new { turnId = scope.TurnId })
                }, AssistantJson.Web),
                cancellationToken);
            if (created.IsSuccess && TryFindGuid(created.Value, out Guid opportunityId, "id"))
            {
                detected.Add(opportunityId);
            }
        }

        return JsonSerializer.Serialize(new
        {
            success = true,
            detectedCount = detected.Count,
            opportunityIds = detected,
            skippedExistingCount = existingProductIds.Count
        }, AssistantJson.Web);
    }

    private Task<Result<string>> OfferAction(
        JsonElement root,
        AssistantToolScope scope,
        string action,
        CancellationToken cancellationToken)
    {
        if (!TryReadGuid(root, out Guid offerId, "offer_id", "offerId"))
        {
            return Task.FromResult(Result.Failure<string>(AssistantErrors.Invalid));
        }

        if (action == "apply")
        {
            return http.SendAsync(
                "Assistant.SalesAi",
                "POST",
                $"v1/sales-ai/offers/{offerId}/apply",
                scope.Bearer,
                JsonSerializer.Serialize(new
                {
                    customerId = scope.CustomerId,
                    storeId = scope.StoreId,
                    idempotencyKey = scope.TurnId.ToString("N")
                }),
                cancellationToken);
        }

        return http.SendAsync(
            "Assistant.SalesAi",
            "POST",
            $"v1/sales-ai/offers/{offerId}/reject",
            scope.Bearer,
            JsonSerializer.Serialize(new
            {
                customerId = scope.CustomerId,
                storeId = scope.StoreId
            }),
            cancellationToken);
    }

    private async Task<Result<string>> PreviewCheckout(JsonElement root, AssistantToolScope scope, CancellationToken cancellationToken)
    {
        Result<string> cart = await AssistantOrderingQueries.GetCartAsync(
            ordering,
            scope.Bearer,
            scope.UserId,
            scope.CustomerId,
            scope.StoreId,
            cancellationToken);
        if (cart.IsFailure || !TryFindGuid(cart.Value, out Guid cartId, "id", "cartId"))
        {
            return Result.Failure<string>(AssistantErrors.Invalid);
        }

        Guid? requestedBranch = TryReadGuid(root, out Guid branchId, "vendor_branch_id", "vendorBranchId")
            && branchId != Guid.Empty
            ? branchId
            : null;
        List<CartBranchSummary> branches = ReadCartBranches(cart.Value);
        if (requestedBranch is null && branches.Count > 1)
        {
            // Do not price every branch as one order. The customer picks one branch in checkout.
            return Result.Success(JsonSerializer.Serialize(new
            {
                requiresVendorBranch = true,
                vendorBranches = branches.Select(branch => new
                {
                    vendorId = branch.VendorId,
                    vendorName = branch.VendorName,
                    vendorBranchId = branch.VendorBranchId,
                    vendorBranchName = branch.VendorBranchName,
                    itemCount = branch.ItemCount,
                    subtotalMinorUnits = branch.SubtotalMinorUnits,
                    discountMinorUnits = branch.DiscountMinorUnits,
                    taxMinorUnits = branch.TaxMinorUnits,
                    payableMinorUnits = branch.PayableMinorUnits
                })
            }, AssistantJson.Web));
        }

        CartBranchSummary? only = branches.Count == 1 ? branches[0] : null;
        Guid? vendorBranchId = requestedBranch ?? only?.VendorBranchId;
        string vendorId = ReadString(root, "vendor_id");
        if (vendorId.Length == 0)
        {
            vendorId = only?.VendorId ?? string.Empty;
        }

        string body = JsonSerializer.Serialize(new
        {
            customerId = scope.CustomerId,
            storeId = scope.StoreId,
            vendorId = vendorId.Length == 0 ? null : vendorId,
            vendorBranchId
        }, AssistantJson.Web);
        return await sender.Send(new CheckoutProxyCommand(cartId, scope.UserId, scope.Bearer, body, false), cancellationToken);
    }

    private static List<CartBranchSummary> ReadCartBranches(string cartJson)
    {
        var branches = new List<CartBranchSummary>();
        try
        {
            using var document = JsonDocument.Parse(string.IsNullOrWhiteSpace(cartJson) ? "{}" : cartJson);
            if (!document.RootElement.TryGetProperty("vendorBranches", out JsonElement nodes)
                || nodes.ValueKind != JsonValueKind.Array)
            {
                return branches;
            }

            foreach (JsonElement node in nodes.EnumerateArray())
            {
                if (node.ValueKind != JsonValueKind.Object
                    || !TryReadGuid(node, out Guid id, "vendorBranchId", "VendorBranchId")
                    || id == Guid.Empty)
                {
                    continue;
                }

                int itemCount = node.TryGetProperty("items", out JsonElement items) && items.ValueKind == JsonValueKind.Array
                    ? items.GetArrayLength()
                    : 0;
                branches.Add(new CartBranchSummary(
                    id,
                    ReadString(node, "vendorId"),
                    ReadString(node, "vendorName"),
                    ReadString(node, "vendorBranchName"),
                    itemCount,
                    ReadInt64(node, "subtotalMinorUnits"),
                    ReadInt64(node, "discountMinorUnits"),
                    ReadInt64(node, "taxMinorUnits"),
                    ReadInt64(node, "payableMinorUnits")));
            }
        }
        catch (JsonException)
        {
            return [];
        }

        return branches;
    }

    private static long ReadInt64(JsonElement root, string name)
    {
        if (!root.TryGetProperty(name, out JsonElement value))
        {
            return 0;
        }

        return value.ValueKind switch
        {
            JsonValueKind.Number when value.TryGetInt64(out long number) => number,
            JsonValueKind.String when long.TryParse(value.GetString(), out long parsed) => parsed,
            _ => 0
        };
    }

    private sealed record CartBranchSummary(
        Guid VendorBranchId,
        string VendorId,
        string VendorName,
        string VendorBranchName,
        int ItemCount,
        long SubtotalMinorUnits,
        long DiscountMinorUnits,
        long TaxMinorUnits,
        long PayableMinorUnits);

    private Task<Result<string>> CompleteFieldSalesVisit(
        JsonElement root,
        AssistantToolScope scope,
        CancellationToken cancellationToken)
    {
        if (!TryReadGuid(root, out Guid visitId, "mission_id", "visit_id", "visitId"))
        {
            return Task.FromResult(Result.Failure<string>(AssistantErrors.Invalid));
        }

        string outcome = ReadString(root, "outcome").Trim().ToLowerInvariant();
        if (outcome is "" or "completed" or "skipped")
        {
            outcome = "no_order";
        }
        return http.SendAsync(
            "Assistant.FieldSales",
            "POST",
            "v1/fieldsales/visits/complete",
            scope.Bearer,
            JsonSerializer.Serialize(new
            {
                visitId,
                outcome
            }),
            cancellationToken);
    }

    private async Task<Result<string>> SuggestSubstitutes(
        JsonElement root,
        AssistantToolScope scope,
        CancellationToken cancellationToken)
    {
        if (!TryReadGuid(root, out Guid productId, "product_id", "productId"))
        {
            return Result.Failure<string>(AssistantErrors.Invalid);
        }

        if (!AssistantCartQuantity.TryParseUnit(ReadString(root, "unit"), out AssistantQuantityUnit unit))
        {
            return Result.Failure<string>(Error.Problem(
                "Assistant.InvalidUnit",
                "واحد باید عدد یا کارتن باشد."));
        }

        decimal amount = AssistantCartPurchase.ReadDecimal(root, "quantity", fallback: 1m);
        if (amount <= 0)
        {
            amount = 1m;
        }

        object[] substitutes = await AssistantCartPurchase.SuggestSubstitutesAsync(
            catalog,
            pricing,
            ordering,
            http,
            scope,
            productId,
            amount,
            unit,
            cancellationToken,
            engagement,
            customers,
            ReadInt(root, "limit", 4));
        return JsonSerializer.Serialize(
            new
            {
                success = true,
                productId,
                substitutes,
                substituteKind = substitutes.Length > 0 ? "ranked" : null,
                requiresConfirmation = substitutes.Length > 0
            },
            AssistantJson.Web);
    }

    private Task<Result<string>> Incoming(JsonElement root, AssistantToolScope scope, CancellationToken cancellationToken)
    {
        string suffix = TryReadGuid(root, out Guid productId, "product_id", "productId")
            ? $"?productId={productId}"
            : string.Empty;
        return Get("Assistant.Inventory", $"v1/inventory/assistant/customer/incoming{suffix}", scope.Bearer, cancellationToken);
    }

    private Task<Result<string>> CompleteSalesAiVisit(
        JsonElement root,
        AssistantToolScope scope,
        CancellationToken cancellationToken)
    {
        if (!TryReadGuid(root, out Guid visitId, "visit_id", "visitId"))
        {
            return Task.FromResult(Result.Failure<string>(AssistantErrors.Invalid));
        }

        return http.SendAsync(
            "Assistant.SalesAi",
            "POST",
            $"v1/sales-ai/visits/{visitId:D}/complete",
            scope.Bearer,
            JsonSerializer.Serialize(new
            {
                customerId = scope.CustomerId,
                storeId = scope.StoreId
            }),
            cancellationToken);
    }

    private Task<Result<string>> RequestCredit(JsonElement root, AssistantToolScope scope, CancellationToken cancellationToken) =>
        http.SendAsync(
            "Assistant.SalesAi",
            "POST",
            "v1/sales-ai/opportunities",
            scope.Bearer,
            JsonSerializer.Serialize(new
            {
                customerId = scope.CustomerId,
                storeId = scope.StoreId,
                title = $"credit-offer-{ReadInt(root, "terms_days", 30)}d",
                score = 1,
                source = "assistant",
                reason = "customer-credit-request",
                opportunityType = "Retention",
                metadataJson = JsonSerializer.Serialize(new
                {
                    requestedTermsDays = ReadInt(root, "terms_days", 30)
                })
            }),
            cancellationToken);

    private async Task<Result<string>> Followup(JsonElement root, AssistantToolScope scope, CancellationToken cancellationToken)
    {
        string template = ReadString(root, "template_key");
        Result sent = string.Equals(template, "order_placed", StringComparison.OrdinalIgnoreCase)
            ? await outbound.NotifyOrderPlacedAsync(scope.UserId, "follow-up", scope.Bearer, cancellationToken)
            : await outbound.NotifyVisitFollowupAsync(scope.UserId, template, scope.Bearer, cancellationToken);

        return sent.IsFailure
            ? Result.Failure<string>(sent.Error)
            : JsonSerializer.Serialize(new { success = true, template });
    }

    private async Task<Result<string>> ApplyVisitDraft(JsonElement root, AssistantToolScope scope, CancellationToken cancellationToken)
    {
        if (!TryReadGuid(root, out Guid visitId, "visit_id", "visitId"))
        {
            return Result.Failure<string>(AssistantErrors.Invalid);
        }

        Result<string> prepared = await http.SendAsync(
            "Assistant.SalesAi",
            "POST",
            $"v1/sales-ai/visits/{visitId}/prepare-draft",
            scope.Bearer,
            JsonSerializer.Serialize(new
            {
                customerId = scope.CustomerId,
                storeId = scope.StoreId
            }),
            cancellationToken);
        if (prepared.IsFailure)
        {
            return prepared;
        }

        Result<string> visits = await Get(
            "Assistant.SalesAi",
            $"v1/sales-ai/visits/{visitId:D}?customerId={scope.CustomerId:D}&storeId={scope.StoreId:D}",
            scope.Bearer,
            cancellationToken);
        (Guid ProductId, int Quantity)[] lines = visits.IsSuccess
            ? [.. EnumerateProductIds(visits.Value).Take(24).Select(id => (id, 1))]
            : [];
        string addedJson = """{"success":false}""";
        if (lines.Length > 0)
        {
            Result<string> added = await AssistantOrderingQueries.AddProductsAsync(
                ordering,
                scope.Bearer,
                scope.UserId,
                scope.CustomerId,
                scope.StoreId,
                lines,
                scope.TurnId.ToString("N"),
                cancellationToken);
            if (added.IsSuccess)
            {
                addedJson = added.Value;
            }
        }

        return JsonSerializer.Serialize(new { success = true, result = addedJson, prepared = prepared.Value }, AssistantJson.Web);
    }

    private Task<Result<string>> ProductPath(
        JsonElement root,
        AssistantToolScope scope,
        Func<Guid, string> path,
        string client,
        CancellationToken cancellationToken)
    {
        if (!TryReadGuid(root, out Guid productId, "product_id", "productId"))
        {
            return Task.FromResult(Result.Failure<string>(AssistantErrors.Invalid));
        }

        return Get(client, path(productId), scope.Bearer, cancellationToken);
    }

    private Task<Result<string>> Get(string client, string path, string bearer, CancellationToken cancellationToken) =>
        http.SendAsync(client, "GET", path, bearer, null, cancellationToken);

    private static Dictionary<string, object> Schema(string name, string description, object parameters, params string[] required)
    {
        if (parameters is Dictionary<string, object> bag && required.Length > 0)
        {
            bag["required"] = required;
        }

        return new()
        {
            ["type"] = "function",
            ["function"] = new Dictionary<string, object>
            {
                ["name"] = name,
                ["description"] = description,
                ["parameters"] = parameters
            }
        };
    }

    private static Dictionary<string, object> Param(params (string Name, string Type)[] fields)
    {
        var properties = new Dictionary<string, object>();
        foreach ((string fieldName, string type) in fields)
        {
            properties[fieldName] = new Dictionary<string, object> { ["type"] = type };
        }

        return new Dictionary<string, object>
        {
            ["type"] = "object",
            ["properties"] = properties
        };
    }

    private static Dictionary<string, object> PriceParams() =>
        new()
        {
            ["type"] = "object",
            ["properties"] = new Dictionary<string, object>
            {
                ["product_ids"] = new Dictionary<string, object>
                {
                    ["type"] = "array",
                    ["items"] = new Dictionary<string, object> { ["type"] = "string" }
                },
                ["product_id"] = new Dictionary<string, object> { ["type"] = "string" },
                ["query"] = new Dictionary<string, object> { ["type"] = "string" }
            }
        };

    private static string ReadString(JsonElement root, string name)
    {
        if (!root.TryGetProperty(name, out JsonElement value))
        {
            return string.Empty;
        }

        return value.ValueKind == JsonValueKind.String ? value.GetString() ?? string.Empty : value.ToString();
    }

    private static int ReadInt(JsonElement root, string name, int fallback)
    {
        if (!root.TryGetProperty(name, out JsonElement value))
        {
            return fallback;
        }

        if (value.TryGetInt32(out int number))
        {
            return number;
        }

        return int.TryParse(value.ToString(), out int parsed) ? parsed : fallback;
    }

    private static decimal ReadDecimal(JsonElement root, string name, decimal fallback) =>
        root.TryGetProperty(name, out JsonElement value) && value.TryGetDecimal(out decimal number)
            ? number
            : fallback;

    private static long ReadLong(JsonElement root, params string[] names)
    {
        foreach (string name in names)
        {
            if (root.TryGetProperty(name, out JsonElement value) && value.TryGetInt64(out long number))
            {
                return number;
            }
        }

        return 0;
    }

    internal static bool ReadSuccess(string json)
    {
        try
        {
            using var document = JsonDocument.Parse(json);
            if (document.RootElement.ValueKind != JsonValueKind.Object)
            {
                return true;
            }

            return !document.RootElement.TryGetProperty("success", out JsonElement flag)
                || flag.ValueKind != JsonValueKind.False;
        }
        catch (JsonException)
        {
            return true;
        }
    }

    private static Guid[] ReadGuidList(JsonElement root, params string[] names)
    {
        var ids = new List<Guid>();
        foreach (string name in names)
        {
            if (!root.TryGetProperty(name, out JsonElement value))
            {
                continue;
            }

            if (value.ValueKind == JsonValueKind.Array)
            {
                foreach (JsonElement item in value.EnumerateArray())
                {
                    if (item.ValueKind == JsonValueKind.String && Guid.TryParse(item.GetString(), out Guid parsed))
                    {
                        ids.Add(parsed);
                    }
                }
            }
            else if (value.ValueKind == JsonValueKind.String)
            {
                foreach (string part in (value.GetString() ?? string.Empty).Split(
                             ',',
                             StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
                {
                    if (Guid.TryParse(part, out Guid parsed))
                    {
                        ids.Add(parsed);
                    }
                }
            }
        }

        return [.. ids.Distinct().Take(24)];
    }

    private static bool TryReadGuid(JsonElement root, out Guid id, params string[] names)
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

            if (value.ValueKind == JsonValueKind.Number && Guid.TryParse(value.ToString(), out id))
            {
                return true;
            }
        }

        id = Guid.Empty;
        return false;
    }

    private static bool TryFindGuid(string json, out Guid id, params string[] names)
    {
        id = Guid.Empty;
        try
        {
            using var document = JsonDocument.Parse(json);
            return TryReadGuid(document.RootElement, out id, names)
                || FindGuidRecursive(document.RootElement, names, out id);
        }
        catch (JsonException)
        {
            return false;
        }
    }

    private static bool FindGuidRecursive(JsonElement element, string[] names, out Guid id)
    {
        if (element.ValueKind == JsonValueKind.Object)
        {
            if (TryReadGuid(element, out id, names))
            {
                return true;
            }

            foreach (JsonProperty property in element.EnumerateObject())
            {
                if (FindGuidRecursive(property.Value, names, out id))
                {
                    return true;
                }
            }
        }
        else if (element.ValueKind == JsonValueKind.Array)
        {
            foreach (JsonElement item in element.EnumerateArray())
            {
                if (FindGuidRecursive(item, names, out id))
                {
                    return true;
                }
            }
        }

        id = Guid.Empty;
        return false;
    }

    private static IEnumerable<Guid> EnumerateProductIds(string json)
    {
        var ids = new List<Guid>();
        try
        {
            using var document = JsonDocument.Parse(json);
            CollectGuids(document.RootElement, ids, "productId", "product_id", "id");
        }
        catch (JsonException)
        {
            return [];
        }

        return ids.Distinct();
    }

    private static void CollectGuids(JsonElement element, List<Guid> ids, params string[] names)
    {
        if (element.ValueKind == JsonValueKind.Object)
        {
            foreach (string name in names)
            {
                if (element.TryGetProperty(name, out JsonElement value)
                    && value.ValueKind == JsonValueKind.String
                    && Guid.TryParse(value.GetString(), out Guid parsed)
                    && (name != "id" || element.TryGetProperty("productId", out _) || element.TryGetProperty("sku", out _)))
                {
                    ids.Add(parsed);
                }
            }

            foreach (JsonProperty property in element.EnumerateObject())
            {
                CollectGuids(property.Value, ids, names);
            }
        }
        else if (element.ValueKind == JsonValueKind.Array)
        {
            foreach (JsonElement item in element.EnumerateArray())
            {
                CollectGuids(item, ids, names);
            }
        }
    }

    private static bool TryParseCategory(string value, out MemoryCategory category) =>
        Enum.TryParse(value.Replace("_", string.Empty), ignoreCase: true, out category);
}
