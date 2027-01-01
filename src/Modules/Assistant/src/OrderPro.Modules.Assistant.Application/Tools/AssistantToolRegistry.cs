using System.Text.Json;
using System.Text.RegularExpressions;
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
    ICatalogQueryApi catalog,
    IPricingQueryApi pricing,
    IEngagementPricingApi engagement,
    ICustomerStoreAccessApi customers,
    IOrderingCartApi ordering,
    AssistantPurchaseHistoryCache purchaseHistory,
    IFinanceApi finance,
    IAssistantHttpGateway http,
    ICustomerMemoryCommandRepository customerMemoryRepository,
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
            Param(("query", "string"), ("queries", "array"), ("brand", "string"), ("brandIds", "array"), ("vendorIds", "array"), ("category_slug", "string"), ("on_promotion_only", "boolean"), ("prefer_discount", "boolean"), ("limit", "integer"))),
        Schema("browse_catalog", "Same as search_products for category/brand browsing. Returns purchasable priced options only.",
            Param(("query", "string"), ("queries", "array"), ("brand", "string"), ("brandIds", "array"), ("vendorIds", "array"), ("category_slug", "string"), ("on_promotion_only", "boolean"), ("prefer_discount", "boolean"), ("limit", "integer"))),
        Schema("get_product_prices", "Resolve shop sell prices for catalog product_ids from search_products. Use this when you already have ids and need prices. Returns price, currency, vendorProductId, skipReason.",
            PriceParams(), "product_ids"),
        Schema("get_cart", "Read current cart lines and totals.", Param()),
        Schema("get_order_items", "Lines of one order with qty and unit price.", Param(("order_number", "string")), "order_number"),
        Schema("get_neighbourhood_basket", "Aggregate purchases of nearby stores. Current store is excluded. Returns sampleSufficient only; other stores and customers are not named.", Param(("scope", "string"))),
        Schema("get_typical_basket", "Typical basket for this store. Optional periodDays (1-3660) limits lookback. Cancelled/rejected orders are excluded. Does not mutate the cart.", Param(("period", "string"), ("periodDays", "integer"))),
        Schema("suggest_promoted_repeats", "Usual products that currently have a promotion.", Param(("period", "string"), ("periodDays", "integer"))),
        Schema("fill_cart_from_history", "Fill the live cart from typical purchase history.", Param(("period", "string"), ("periodDays", "integer"))),
        Schema("reorder_to_cart", "Add lines of a past order to the cart.", Param(("order_number", "string")), "order_number"),
        Schema("add_to_cart", "Add catalog products to the live cart. Use product_id from the latest suggestion list, or from_shown_list=true to add every orderable item in that list. quantity is optional; without it the first allowed base quantity is used. unit is piece (عدد) or carton (کارتن). Carton converts with that product PiecesPerCarton, not PackSize. PackSize is only the order step. only_available=true adds only lines that pass stock for the final quantity. After this, stop tools and report the Persian per-line summary.", Param(("product_id", "string"), ("product_query", "string"), ("barcode", "string"), ("quantity", "number"), ("unit", "string"), ("only_available", "boolean"), ("from_shown_list", "boolean"))),
        Schema("remove_from_cart", "Remove a catalog product from the live cart. product_id from search_products or get_cart. After this, stop tools and report the result.", Param(("product_id", "string")), "product_id"),
        Schema("get_recent_orders", "Recent orders: number, status, amount.", Param()),
        Schema("get_wallet_and_credit", "Wallet balance and remaining credit.", Param()),
        Schema("get_cart_discount_hints", "Near-miss discount opportunities for the current cart from Ordering suggestions. Pass vendor_branch_id when the cart has more than one branch.", Param(("vendor_branch_id", "string"))),
        Schema("get_cart_discount_suggestions", "Validated next-tier and high-discount cart suggestions from Ordering (cap 10). Requires cart_id from get_cart. Pass vendor_branch_id when the customer asks about one branch.", Param(("cart_id", "string"), ("vendor_branch_id", "string")), "cart_id"),
        Schema("propose_customer_memory", "Propose a customer preference. category is OrderSchedule, PreferredBrand, AvoidedBrand, PreferredProduct, Packaging, or Delivery. This only proposes; it does not confirm.", Param(("category", "string"), ("value", "string")), "category", "value"),
        Schema("get_sales_policy_summary", "Active sales policy summary.", Param()),
        Schema("detect_sales_opportunities", "Detect and persist missing replenishment opportunities from this store's purchase history.", Param()),
        Schema("list_personalized_offers", "List active personalized offers.", Param()),
        Schema("generate_personalized_offers", "Generate/refresh personalized offers.", Param()),
        Schema("apply_personalized_offer", "Apply a personalized offer to the cart.", Param(("offer_id", "string")), "offer_id"),
        Schema("reject_personalized_offer", "Reject a personalized offer.", Param(("offer_id", "string")), "offer_id"),
        Schema("preview_checkout", "Checkout preview for one vendor branch. Pass vendor_branch_id when the cart has more than one branch. Other branches stay in the cart. Raw stock quantities are never returned.", Param(("vendor_id", "string"), ("vendor_branch_id", "string"))),
        Schema("get_order_status", "Status of one store-scoped order.", Param(("order_number", "string")), "order_number"),
        Schema("get_visit_plan", "Today's visits in the configured local business day, in route order. Visitor permission is required.", Param()),
        Schema("complete_visit_mission", "Complete a FieldSales visit. outcome must be no_order, closed, owner_absent, or refused; ordered requires the checkout flow.", Param(("mission_id", "string"), ("outcome", "string")), "mission_id"),
        Schema("fill_shelf_from_filters", "Fill the cart from brand/category/promotion filters. quantity and unit apply to every selected product. brandIds and vendorIds follow the Catalog contract.",
            Param(("quantity", "number"), ("unit", "string"), ("max_items", "integer"), ("brand", "string"), ("brandIds", "array"), ("vendorIds", "array"), ("category", "string"), ("category_slug", "string"), ("on_promotion_only", "boolean"), ("only_available", "boolean"), ("query", "string"))),
        Schema("check_availability", "Store-scoped orderability for shown products. Pass product_id or product_ids, optional quantity and unit (piece|carton). Returns orderabilityStatus only (never raw stock). If a specific product is not orderable, purchasable substitutes may be included. Does not change the cart.", Param(("product_id", "string"), ("product_ids", "array"), ("quantity", "number"), ("unit", "string"))),
        Schema("suggest_substitutes", "Same-category/brand substitutes that are purchasable for this store. Prefer check_availability which may already attach substitutes.", Param(("product_id", "string"), ("quantity", "number"), ("unit", "string"), ("limit", "integer")), "product_id"),
        Schema("list_incoming_stock", "Incoming stock / ETA.", Param(("product_id", "string"))),
        Schema("get_credit_terms", "Approved credit terms and remaining balance.", Param()),
        Schema("request_credit_offer", "Record a customer credit request as a sales opportunity. This does not open a finance case or manager approval.", Param(("terms_days", "integer")), "terms_days"),
        Schema("schedule_visit_followup", "Send a fixed SMS/Push follow-up template.", Param(("template_key", "string"))),
        Schema("get_daily_briefing", "Daily sales manager briefing.", Param()),
        Schema("get_scheduled_visit", "Active scheduled visit and draft cart.", Param()),
        Schema("apply_visit_draft_to_cart", "Apply scheduled visit draft lines to the live cart.", Param(("visit_id", "string"))),
        Schema("complete_scheduled_visit", "Close a scheduled visit. visit_id is required. The service records closure for the current customer and store and does not accept a separate outcome.", Param(("visit_id", "string")), "visit_id")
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

        Result<AssistantToolResult>? blocked = GuardExecution("add_to_cart", scope);
        if (blocked is not null)
        {
            return blocked;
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
                if (root.ValueKind != JsonValueKind.Object)
                {
                    return Result.Failure<AssistantToolResult>(AssistantErrors.Invalid);
                }
                bool lineOnlyAvailable = AssistantCartPurchase.ReadBool(root, "only_available")
                    || AssistantCartPurchase.ReadBool(root, "onlyAvailable");
                onlyAvailable = requests.Count == 0 ? lineOnlyAvailable : onlyAvailable && lineOnlyAvailable;
                bool fromShown = AssistantCartPurchase.ReadBool(root, "from_shown_list")
                    || AssistantCartPurchase.ReadBool(root, "fromShownList");
                if (!AssistantCartQuantity.TryParseUnit(ReadString(root, "unit"), out AssistantQuantityUnit unit))
                {
                    return Result.Failure<AssistantToolResult>(Error.Problem(
                        "Assistant.InvalidUnit",
                        "واحد باید عدد یا کارتن باشد."));
                }

                decimal amount = AssistantCartPurchase.ReadDecimal(root, "quantity", fallback: 0m);
                if (amount < 0)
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
                        int shownIndex = requests.FindIndex(item => item.ProductId == shownId);
                        if (shownIndex >= 0)
                        {
                            requests[shownIndex] = (shownId, amount, unit);
                        }
                        else
                        {
                            requests.Add((shownId, amount, unit));
                        }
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

                int existing = requests.FindIndex(item => item.ProductId == productId);
                if (existing >= 0)
                {
                    requests[existing] = (productId, amount, unit);
                }
                else
                {
                    requests.Add((productId, amount, unit));
                }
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
                ReadSuccess("add_to_cart", payload.Value));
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

        var toolWatch = System.Diagnostics.Stopwatch.StartNew();
        try
        {
        JsonDocument document;
        try
        {
            document = JsonDocument.Parse(string.IsNullOrWhiteSpace(argumentsJson) ? "{}" : argumentsJson);
        }
        catch (JsonException)
        {
            return Result.Failure<AssistantToolResult>(AssistantErrors.Invalid);
        }

        using (document)
        {
        JsonElement root = document.RootElement;
        if (root.ValueKind != JsonValueKind.Object)
        {
            return Result.Failure<AssistantToolResult>(AssistantErrors.Invalid);
        }

        string normalized = name.Trim().ToLowerInvariant();
        Result<AssistantToolResult>? blocked = GuardExecution(normalized, scope);
        if (blocked is not null)
        {
            return blocked;
        }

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
            "get_neighbourhood_basket" => await NeighbourhoodBasketJson(root, scope, cancellationToken),
            "fill_cart_from_history" => await FillFromHistory(root, scope, cancellationToken),
            "fill_shelf_from_filters" => await FillShelf(root, scope, cancellationToken),
            "suggest_promoted_repeats" => await SuggestPromoted(root, scope, cancellationToken),
            "get_wallet_and_credit" => await AssistantFinanceQueries.GetWalletAndCreditAsync(
                finance,
                scope.CustomerId,
                scope.UserId,
                cancellationToken),
            "get_cart_discount_hints" => await DiscountHints(root, scope, cancellationToken),
            "get_cart_discount_suggestions" => await CartDiscountSuggestions(root, scope, cancellationToken),
            "propose_customer_memory" => await ProposeMemory(root, scope, cancellationToken),
            "get_sales_policy_summary" => await SalesPolicySummary(scope, cancellationToken),
            "detect_sales_opportunities" => await DetectOpportunities(scope, cancellationToken),
            "list_personalized_offers" => await ListUsableOffers(scope, cancellationToken),
            "generate_personalized_offers" => await GenerateOffers(scope, cancellationToken),
            "apply_personalized_offer" => await OfferAction(root, scope, "apply", cancellationToken),
            "reject_personalized_offer" => await OfferAction(root, scope, "reject", cancellationToken),
            "preview_checkout" => await PreviewCheckout(root, scope, cancellationToken),
            "get_visit_plan" => await VisitPlan(scope, cancellationToken),
            "complete_visit_mission" => await CompleteFieldSalesVisit(root, scope, cancellationToken),
            "check_availability" => await AssistantCartPurchase.CheckAvailabilityAsync(
                catalog, pricing, ordering, http, root, scope, cancellationToken, engagement, customers),
            "suggest_substitutes" => await SuggestSubstitutes(root, scope, cancellationToken),
            "list_incoming_stock" => await Incoming(root, scope, cancellationToken),
            "get_credit_terms" => await CreditTerms(scope, cancellationToken),
            "request_credit_offer" => await RequestCredit(root, scope, cancellationToken),
            "schedule_visit_followup" => await Followup(root, scope, cancellationToken),
            "get_daily_briefing" => await DailyBriefing(scope, cancellationToken),
            "get_scheduled_visit" => await ScheduledVisit(scope, cancellationToken),
            "apply_visit_draft_to_cart" => await ApplyVisitDraft(root, scope, cancellationToken),
            "complete_scheduled_visit" => await CompleteSalesAiVisit(root, scope, cancellationToken),
            _ => Result.Failure<string>(AssistantErrors.UnknownTool)
        };

        if (payload.IsFailure)
        {
            return Result.Failure<AssistantToolResult>(payload.Error);
        }

        string body = payload.Value;
        if (string.IsNullOrWhiteSpace(body)
            && normalized is "reject_personalized_offer" or "apply_personalized_offer" or "complete_scheduled_visit")
        {
            body = JsonSerializer.Serialize(new
            {
                success = true,
                status = normalized == "reject_personalized_offer" ? "rejected" : "accepted",
                emptyBody = true,
                offerId = ReadString(root, "offer_id").Length > 0 ? ReadString(root, "offer_id") : ReadString(root, "offerId"),
                visitId = ReadString(root, "visit_id").Length > 0 ? ReadString(root, "visit_id") : ReadString(root, "visitId")
            }, AssistantJson.Web);
        }

        payload = Result.Success(AssistantStockPrivacy.Redact(normalized, body));

        return new AssistantToolResult(
            normalized,
            argumentsJson,
            payload.Value,
            IsMutating(normalized),
            ReadSuccess(normalized, payload.Value));
        }
        }
        finally
        {
            toolWatch.Stop();
            AssistantRequestCache.Current?.NoteStage("assistant.tool.execution", toolWatch.ElapsedMilliseconds);
            AssistantRequestCache.Current?.NoteToolSizes(argumentsJson?.Length ?? 0, 0);
        }
    }

    private Result<AssistantToolResult>? GuardExecution(string tool, AssistantToolScope scope)
    {
        if (!AssistantToolAccess.Allows(tool, scope.Permissions))
        {
            return Result.Failure<AssistantToolResult>(Error.Problem(
                "Assistant.ToolDenied",
                "این ابزار برای مجوز فعلی شما در دسترس نیست."));
        }

        if (!AssistantToolConsent.Allows(tool, scope.UserMessage, scope.RecentUserMessages, scope.ExplicitCartWrite))
        {
            return Result.Success(new AssistantToolResult(
                tool,
                "{}",
                JsonSerializer.Serialize(new
                {
                    success = false,
                    status = "needs_confirmation",
                    message = "برای این عملیات درخواست روشن یا تأیید مشخص شما لازم است."
                }, AssistantJson.Web),
                Mutating.Contains(tool),
                false));
        }

        return null;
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
        if (cards.IsFailure)
        {
            return Result.Failure<string>(cards.Error);
        }

        List<AssistantProductHit> hits;
        try
        {
            hits = [.. AssistantCatalogHits.Parse(cards.Value, ids.Length)];
        }
        catch (JsonException)
        {
            return Result.Failure<string>(Error.Problem(
                "Assistant.CatalogPayloadInvalid",
                "پاسخ کاتالوگ خوانده نشد."));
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
        bool fromShown = AssistantCartPurchase.ReadBool(root, "from_shown_list")
            || AssistantCartPurchase.ReadBool(root, "fromShownList");
        if (fromShown || !TryReadGuid(root, out Guid productId, "product_id", "productId"))
        {
            Result<AssistantToolResult> batch = await ExecuteAddProductsBatchAsync(
                [root.GetRawText()],
                scope,
                cancellationToken);
            return batch.IsFailure
                ? Result.Failure<string>(batch.Error)
                : batch.Value.ResultJson;
        }

        if (!AssistantCartQuantity.TryParseUnit(ReadString(root, "unit"), out AssistantQuantityUnit unit))
        {
            return Result.Failure<string>(Error.Problem(
                "Assistant.InvalidUnit",
                "واحد باید عدد یا کارتن باشد."));
        }

        decimal amount = AssistantCartPurchase.ReadDecimal(root, "quantity", fallback: 0m);
        if (amount < 0)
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
            cancellationToken,
            $"{scope.TurnId:N}-{productId:N}");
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

        string search = OrderSearchKey(number);
        Result<string> list = await AssistantOrderingQueries.GetRecentOrdersAsync(
            ordering, scope.Bearer, scope.UserId, scope.CustomerId, scope.StoreId, 20, cancellationToken, search);
        if (list.IsFailure)
        {
            return list;
        }

        Guid[] matches = MatchOrders(list.Value, number);
        if (matches.Length != 1)
        {
            return JsonSerializer.Serialize(new
            {
                success = false,
                outcome = matches.Length == 0 ? "not_found" : "ambiguous",
                orderNumber = number,
                message = matches.Length == 0
                    ? "سفارشی با این شماره در همین فروشگاه پیدا نشد."
                    : "چند سفارش با این شماره پیدا شد. شماره دقیق را بگویید."
            }, AssistantJson.Web);
        }

        return await ordering.GetOrderAsync(
            scope.UserId,
            matches[0],
            scope.CustomerId,
            scope.StoreId,
            scope.Bearer,
            cancellationToken);
    }

    private static string OrderSearchKey(string number)
    {
        string trimmed = number.Trim();
        int dash = trimmed.LastIndexOf('-');
        return dash >= 0 && dash < trimmed.Length - 1 ? trimmed[(dash + 1)..] : trimmed;
    }

    private static Guid[] MatchOrders(string json, string requested)
    {
        var matches = new List<Guid>();
        try
        {
            using var document = JsonDocument.Parse(json);
            JsonElement root = document.RootElement;
            JsonElement items = root;
            if (root.ValueKind == JsonValueKind.Object
                && root.TryGetProperty("items", out JsonElement nested))
            {
                items = nested;
            }
            if (items.ValueKind != JsonValueKind.Array)
            {
                return [];
            }

            foreach (JsonElement item in items.EnumerateArray())
            {
                if (!TryReadGuid(item, out Guid id, "id", "orderId"))
                {
                    continue;
                }

                string visible = string.Empty;
                if (item.TryGetProperty("createdAtUtc", out JsonElement created)
                    && DateTime.TryParse(created.GetString(), System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.RoundtripKind, out DateTime createdAt))
                {
                    visible = $"ORD-{createdAt:yyyyMMdd}-{id.ToString("N")[..8].ToUpperInvariant()}";
                }
                if (string.Equals(requested, id.ToString(), StringComparison.OrdinalIgnoreCase)
                    || string.Equals(requested, visible, StringComparison.OrdinalIgnoreCase)
                    || string.Equals(requested, id.ToString("N")[..8], StringComparison.OrdinalIgnoreCase))
                {
                    matches.Add(id);
                }
            }
        }
        catch (JsonException)
        {
            return [];
        }

        return [.. matches.Distinct()];
    }

    private async Task<Result<string>> Reorder(JsonElement root, AssistantToolScope scope, CancellationToken cancellationToken)
    {
        string number = ReadString(root, "order_number");
        if (!Guid.TryParse(number, out Guid orderId))
        {
            Result<string> list = await AssistantOrderingQueries.GetRecentOrdersAsync(
                ordering,
                scope.Bearer,
                scope.UserId,
                scope.CustomerId,
                scope.StoreId,
                20,
                cancellationToken,
                OrderSearchKey(number));
            if (list.IsFailure)
            {
                return list;
            }

            Guid[] matches = MatchOrders(list.Value, number);
            if (matches.Length != 1)
            {
                return Result.Failure<string>(Error.Problem(
                    "Assistant.OrderNotResolved",
                    "شماره سفارش در همین فروشگاه به یک سفارش قطعی نرسید."));
            }

            orderId = matches[0];
        }

        Result<string> reordered = await ordering.ReorderAsync(
            scope.UserId,
            orderId,
            scope.StoreId,
            $"{scope.TurnId:N}-{orderId:N}",
            scope.Bearer,
            pricingUserId: scope.PricingUserId == Guid.Empty ? scope.UserId : scope.PricingUserId,
            isVisitorSession: scope.IsVisitorSession,
            cancellationToken: cancellationToken);
        AssistantRequestCache.Current?.InvalidateMutableReads();
        return reordered;
    }

    private async Task<Result<string>> TypicalBasketJson(
        AssistantToolScope scope,
        JsonElement root,
        CancellationToken cancellationToken)
    {
        if (!TryReadPeriodDays(root, out int? periodDays, out string? periodError))
        {
            return Result.Failure<string>(Error.Problem("Assistant.InvalidPeriod", periodError ?? "بازه نامعتبر است."));
        }

        Result<IReadOnlyList<OrderingTypicalBasketLine>> basket = await purchaseHistory.GetTypicalBasketAsync(
            scope.UserId,
            scope.CustomerId,
            scope.StoreId,
            periodDays,
            cancellationToken);
        if (basket.IsFailure)
        {
            return Result.Failure<string>(basket.Error);
        }

        return JsonSerializer.Serialize(new
        {
            success = true,
            status = basket.Value.Count == 0 ? "empty" : "ok",
            periodDays,
            items = basket.Value
        }, AssistantJson.Web);
    }

    private async Task<Result<string>> NeighbourhoodBasketJson(
        JsonElement root,
        AssistantToolScope scope,
        CancellationToken cancellationToken)
    {
        string requestedScope = root.ValueKind == JsonValueKind.Object ? ReadString(root, "scope") : string.Empty;
        if (requestedScope.Length > 0
            && !string.Equals(requestedScope, "nearby", StringComparison.OrdinalIgnoreCase)
            && !string.Equals(requestedScope, "current", StringComparison.OrdinalIgnoreCase))
        {
            return Result.Failure<string>(Error.Problem(
                "Assistant.InvalidScope",
                "محدوده خرید اطراف فقط از فروشگاه فعال همین گفتگو خوانده می\u200Cشود."));
        }

        Result<OrderingNeighbourhoodBasket> basket = await purchaseHistory.GetNeighbourhoodBasketAsync(
            scope.UserId,
            scope.CustomerId,
            scope.StoreId,
            cancellationToken);
        if (basket.IsFailure)
        {
            return Result.Failure<string>(basket.Error);
        }

        bool sufficient = basket.Value.SampleSufficient;
        return JsonSerializer.Serialize(new
        {
            success = true,
            sampleSufficient = sufficient,
            independentStoreCount = sufficient ? basket.Value.IndependentStoreCount : 0,
            status = sufficient ? "ok" : "insufficient_sample",
            items = sufficient ? basket.Value.Items : []
        }, AssistantJson.Web);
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

        return TryReadPeriodDays(root, out int? parsed, out _) ? parsed : null;
    }

    private static bool TryReadPeriodDays(JsonElement root, out int? periodDays, out string? error)
    {
        periodDays = null;
        error = null;
        if (root.ValueKind != JsonValueKind.Object)
        {
            return true;
        }

        if (root.TryGetProperty("periodDays", out JsonElement daysNode))
        {
            if (!daysNode.TryGetInt32(out int days) || days < 1 || days > 3660)
            {
                error = "بازه روز باید بین ۱ و ۳۶۶۰ باشد.";
                return false;
            }

            periodDays = days;
            return true;
        }

        string period = ReadString(root, "period");
        if (period.Length == 0)
        {
            return true;
        }

        MatchCollection numbers = Regex.Matches(period, @"\d+", RegexOptions.CultureInvariant, TimeSpan.FromMilliseconds(100));
        if (numbers.Count != 1
            || !int.TryParse(numbers[0].Value, out int parsed)
            || parsed < 1
            || parsed > 3660)
        {
            error = "بازه باید یک عدد روز معتبر باشد.";
            return false;
        }

        periodDays = parsed;
        return true;
    }

    private async Task<Result<string>> CartDiscountSuggestions(
        JsonElement root,
        AssistantToolScope scope,
        CancellationToken cancellationToken)
    {
        if (!TryReadGuid(root, out Guid cartId, "cart_id", "cartId") || cartId == Guid.Empty)
        {
            Result<string> current = await AssistantOrderingQueries.GetCartAsync(
                ordering,
                scope.Bearer,
                scope.UserId,
                scope.CustomerId,
                scope.StoreId,
                cancellationToken);
            if (current.IsFailure || !TryReadCartId(current.Value, out cartId))
            {
                return Result.Failure<string>(AssistantErrors.Invalid);
            }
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

        AssistantRequestCache? cache = AssistantRequestCache.Current;
        string cacheKey = $"{cartId:N}:{vendorBranchId:N}";
        if (cache is not null && cache.TryGetDiscountSuggestions(cacheKey, out Result<string> cached))
        {
            return cached.IsFailure
                ? cached
                : Result.Success(AssistantDiscountSuggestionSummary.Summarize(cached.Value));
        }

        var suggestionWatch = System.Diagnostics.Stopwatch.StartNew();
        Result<string> suggestions = await ordering.GetCartDiscountSuggestionsAsync(
            scope.UserId,
            cartId,
            scope.Bearer,
            pricingUserId: scope.PricingUserId == Guid.Empty ? scope.UserId : scope.PricingUserId,
            isVisitorSession: scope.IsVisitorSession,
            vendorBranchId: vendorBranchId,
            cancellationToken: cancellationToken);
        suggestionWatch.Stop();
        cache?.NoteStage("assistant.cart.suggestions", suggestionWatch.ElapsedMilliseconds);
        cache?.RememberDiscountSuggestions(cacheKey, suggestions);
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

        (Guid ProductId, int Quantity)[] lines = ReadHistoryLines(basket.Value);
        if (lines.Length == 0)
        {
            return JsonSerializer.Serialize(new { success = false, outcome = "unchanged", added_count = 0, source = basket.Value }, AssistantJson.Web);
        }

        Result<string>? stepCheck = await ConfirmHistorySteps(lines, scope, cancellationToken);
        if (stepCheck is not null)
        {
            return stepCheck.Value;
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
        return added;
    }

    private async Task<Result<string>> FillShelf(JsonElement root, AssistantToolScope scope, CancellationToken cancellationToken)
    {
        bool promotionOnly = AssistantCartPurchase.ReadBool(root, "on_promotion_only")
            || AssistantCartPurchase.ReadBool(root, "onPromotionOnly");
        bool hasFilter = !string.IsNullOrWhiteSpace(ReadString(root, "brand"))
            || !string.IsNullOrWhiteSpace(ReadString(root, "category_slug"))
            || !string.IsNullOrWhiteSpace(ReadString(root, "category"))
            || !string.IsNullOrWhiteSpace(ReadString(root, "query"))
            || ReadGuidList(root, "brandIds", "brand_ids").Length > 0
            || ReadGuidList(root, "vendorIds", "vendor_ids").Length > 0
            || promotionOnly;
        if (!hasFilter && (scope.ShownProductIds is null || scope.ShownProductIds.Count == 0))
        {
            return Result.Failure<string>(Error.Problem(
                "Assistant.ShelfFilterRequired",
                "برای پر کردن سبد باید مجموعه کالا، فیلتر یا پیشنهاد مشخص قبلی معلوم باشد."));
        }

        JsonElement searchRoot = root;
        if (string.IsNullOrWhiteSpace(ReadString(root, "category_slug"))
            && !string.IsNullOrWhiteSpace(ReadString(root, "category")))
        {
            searchRoot = JsonSerializer.SerializeToElement(new
            {
                query = ReadString(root, "query"),
                brand = ReadString(root, "brand"),
                brandIds = ReadGuidList(root, "brandIds", "brand_ids"),
                vendorIds = ReadGuidList(root, "vendorIds", "vendor_ids"),
                category_slug = ReadString(root, "category"),
                on_promotion_only = promotionOnly,
                prefer_discount = promotionOnly,
                limit = ReadInt(root, "max_items", 8)
            });
        }

        Result<string> catalogJson;
        if (!hasFilter && scope.ShownProductIds is { Count: > 0 })
        {
            catalogJson = await LoadShownShelfAsync(scope, promotionOnly, cancellationToken);
            if (catalogJson.IsFailure)
            {
                return catalogJson;
            }
        }
        else
        {
            catalogJson = await SearchCatalog(searchRoot, scope, cancellationToken);
            if (catalogJson.IsFailure)
            {
                return catalogJson;
            }
        }

        int maxItems = Math.Clamp(ReadInt(root, "max_items", 8), 1, 24);
        decimal quantity = AssistantCartPurchase.ReadDecimal(root, "quantity", fallback: 0m);
        if (quantity < 0)
        {
            return Result.Failure<string>(Error.Problem(
                "Assistant.InvalidQuantity",
                "تعداد باید بزرگ\u200Cتر از صفر باشد."));
        }

        if (!AssistantCartQuantity.TryParseUnit(ReadString(root, "unit"), out AssistantQuantityUnit unit))
        {
            return Result.Failure<string>(Error.Problem(
                "Assistant.InvalidUnit",
                "واحد باید عدد یا کارتن باشد."));
        }

        Guid[] productIds = [.. ReadConfirmedShelfLines(catalogJson.Value, promotionOnly).Take(maxItems)];
        if (productIds.Length == 0)
        {
            return JsonSerializer.Serialize(new { success = false, outcome = "unchanged", added_count = 0 }, AssistantJson.Web);
        }

        bool onlyAvailable = AssistantCartPurchase.ReadBool(root, "only_available")
            || AssistantCartPurchase.ReadBool(root, "onlyAvailable");
        return await AssistantCartPurchase.AddPreparedAsync(
            catalog,
            pricing,
            ordering,
            http,
            [.. productIds.Select(id => (id, quantity, unit))],
            scope,
            scope.TurnId.ToString("N"),
            onlyAvailable,
            cancellationToken);
    }

    private async Task<Result<string>> SuggestPromoted(
        JsonElement root,
        AssistantToolScope scope,
        CancellationToken cancellationToken)
    {
        Result<string> basket = await TypicalBasketJson(scope, root, cancellationToken);
        if (basket.IsFailure)
        {
            return basket;
        }

        var items = new List<object>();
        OrderingTypicalBasketLine[] repeats = [.. ReadTypicalLines(basket.Value)];
        if (repeats.Length == 0)
        {
            return JsonSerializer.Serialize(new { success = true, status = "empty", items }, AssistantJson.Web);
        }

        Guid[] productIds = [.. repeats.Select(line => line.ProductId).Distinct()];
        string cardsBody = JsonSerializer.Serialize(new { productIds }, AssistantJson.Web);
        Result<string> cards = await http.SendAsync(
            "Assistant.Catalog",
            "POST",
            $"v1/catalog/products/by-ids?customerId={scope.CustomerId}&storeId={scope.StoreId}",
            scope.Bearer,
            cardsBody,
            cancellationToken);
        if (cards.IsFailure)
        {
            return cards;
        }

        AssistantProductHit[] visible = [.. AssistantCatalogHits.Parse(cards.Value, productIds.Length)
            .Where(hit => productIds.Contains(hit.ProductId))];
        var quantities = repeats
            .GroupBy(line => line.ProductId)
            .ToDictionary(group => group.Key, group => Math.Max(1, group.First().Quantity));
        IReadOnlyList<AssistantProductHit> priced = await AssistantPricingQueries.ApplyOffersAsync(
            pricing,
            scope.Bearer,
            scope.CustomerId,
            scope.StoreId,
            scope.UserId,
            visible,
            quantities,
            cancellationToken);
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

        foreach (OrderingTypicalBasketLine line in repeats)
        {
            AssistantProductHit? hit = confirmed.Hits.FirstOrDefault(item => item.ProductId == line.ProductId);
            if (hit is null || !string.IsNullOrWhiteSpace(hit.SkipReason) || hit.Price is null)
            {
                continue;
            }

            int quantity = line.Quantity > 0 ? line.Quantity : 1;
            Result<string> availability = await AssistantCartPurchase.CheckAvailabilityAsync(
                catalog,
                pricing,
                ordering,
                http,
                JsonSerializer.SerializeToElement(new { product_id = line.ProductId, quantity, unit = "piece" }),
                scope,
                cancellationToken,
                engagement,
                customers);
            if (availability.IsFailure || !IsProductOrderable(availability.Value, line.ProductId))
            {
                continue;
            }

            if (!hit.DiscountConfirmed)
            {
                continue;
            }

            items.Add(new
            {
                productId = line.ProductId,
                quantity,
                seenIn = line.SeenIn,
                occasionCount = line.OccasionCount,
                price = hit.FinalUnitPrice ?? hit.Price,
                discountConfirmed = hit.DiscountConfirmed,
                discountPercent = hit.DiscountPercent,
                orderabilityStatus = "orderable"
            });
        }

        return JsonSerializer.Serialize(new
        {
            success = true,
            status = items.Count == 0 ? "empty" : "ok",
            items
        }, AssistantJson.Web);
    }

    private async Task<Result<string>> DiscountHints(AssistantToolScope scope, CancellationToken cancellationToken) =>
        await DiscountHints(default, scope, cancellationToken);

    private async Task<Result<string>> DiscountHints(
        JsonElement root,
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
            return Result.Failure<string>(cart.Error);
        }

        if (!TryReadCartId(cart.Value, out Guid cartId) || cartId == Guid.Empty)
        {
            return Result.Failure<string>(AssistantErrors.Invalid);
        }

        List<CartBranchSummary> branches = ReadCartBranches(cart.Value);
        Guid? vendorBranchId = root.ValueKind == JsonValueKind.Object
            && TryReadGuid(root, out Guid requested, "vendor_branch_id", "vendorBranchId")
            && requested != Guid.Empty
            ? requested
            : null;
        if (branches.Count > 1 && vendorBranchId is null)
        {
            return JsonSerializer.Serialize(new
            {
                success = false,
                status = "requires_vendor_branch",
                message = "سبد چند شعبه دارد. برای راهنمای تخفیف یک شعبه را انتخاب کنید."
            }, AssistantJson.Web);
        }

        if (branches.Count == 0)
        {
            return JsonSerializer.Serialize(new { success = true, status = "empty", items = Array.Empty<object>() }, AssistantJson.Web);
        }

        vendorBranchId ??= branches[0].VendorBranchId;
        if (branches.All(branch => branch.VendorBranchId != vendorBranchId))
        {
            return Result.Failure<string>(AssistantErrors.Invalid);
        }

        AssistantRequestCache? cache = AssistantRequestCache.Current;
        string cacheKey = $"{cartId:N}:{vendorBranchId:N}:{ReadCartRowVersion(cart.Value)}";
        if (cache is not null && cache.TryGetDiscountSuggestions(cacheKey, out Result<string> cached))
        {
            return cached.IsFailure
                ? cached
                : Result.Success(AssistantDiscountSuggestionSummary.Summarize(cached.Value));
        }

        var suggestionWatch = System.Diagnostics.Stopwatch.StartNew();
        Result<string> suggestions = await ordering.GetCartDiscountSuggestionsAsync(
            scope.UserId,
            cartId,
            scope.Bearer,
            vendorBranchId: vendorBranchId,
            cancellationToken: cancellationToken);
        suggestionWatch.Stop();
        cache?.NoteStage("assistant.cart.suggestions", suggestionWatch.ElapsedMilliseconds);
        cache?.RememberDiscountSuggestions(cacheKey, suggestions);
        return suggestions.IsFailure
            ? suggestions
            : Result.Success(AssistantDiscountSuggestionSummary.Summarize(suggestions.Value));
    }

    private async Task<Result<string>> ProposeMemory(JsonElement root, AssistantToolScope scope, CancellationToken cancellationToken)
    {
        string categoryText = ReadString(root, "category");
        if (categoryText.Length == 0 || categoryText.All(char.IsDigit) || !TryParseCategory(categoryText, out MemoryCategory category))
        {
            return Result.Failure<string>(Error.Problem(
                "Assistant.InvalidMemoryCategory",
                "نوع ترجیح باید یکی از مقدارهای تعریف\u200Cشده باشد."));
        }

        string memoryValue = ReadString(root, "value");
        if (LooksSensitiveMemory(memoryValue))
        {
            return Result.Failure<string>(Error.Problem(
                "Assistant.SensitiveMemoryRejected",
                "اطلاعات مالی، رمز یا دستور سیستمی در حافظه ثبت نمی\u200Cشود."));
        }

        IReadOnlyList<CustomerMemory> existing = await customerMemoryRepository.ListCustomerMemoriesAsync(
            scope.CustomerId,
            scope.StoreId,
            DateTime.UtcNow,
            cancellationToken);
        string valueHash = AgentTurn.Fingerprint(memoryValue.Trim().ToLowerInvariant());
        CustomerMemory? duplicate = existing.FirstOrDefault(item =>
            item.Category == category
            && string.Equals(item.ValueHash, valueHash, StringComparison.OrdinalIgnoreCase)
            && item.MatchesScope(scope.CustomerId, scope.StoreId));
        if (duplicate is not null)
        {
            return JsonSerializer.Serialize(new
            {
                success = true,
                memoryId = duplicate.Id,
                category = duplicate.Category.ToString(),
                status = duplicate.Status.ToString(),
                replayed = true
            });
        }

        Result<CustomerMemory> created = CustomerMemory.Propose(
            scope.UserId,
            scope.CustomerId,
            scope.StoreId,
            category,
            memoryValue,
            DateTime.UtcNow,
            scope.TurnId);
        if (created.IsFailure)
        {
            return Result.Failure<string>(created.Error);
        }

        customerMemoryRepository.Add(created.Value);
        try
        {
            await unitOfWork.SaveChangesAsync(cancellationToken);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            return Result.Failure<string>(Error.Problem(
                "Assistant.DependencyUnavailable",
                "ثبت ترجیح انجام نشد."));
        }

        return JsonSerializer.Serialize(new { success = true, memoryId = created.Value.Id, category = category.ToString(), status = "Proposed", replayed = false });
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

        Result<HashSet<Guid>> offered = await ReadOfferedProductIds(scope, cancellationToken);
        if (offered.IsFailure)
        {
            return Result.Failure<string>(offered.Error);
        }

        Guid[] productIds =
        [
            .. ReadOpportunityProductIds(opportunities.Value)
                .Where(productId => !offered.Value.Contains(productId))
                .Take(5)
        ];
        var generated = new List<JsonElement>();
        var skipped = new List<object>();
        foreach (Guid productId in productIds)
        {
            Result<(decimal Amount, int Quantity)> terms = await ReadOfferTerms(productId, scope, cancellationToken);
            int suggestedQuantity = ReadTypicalQuantity(await TypicalBasketJson(scope, default, cancellationToken), productId);
            if (terms.IsFailure || suggestedQuantity <= 0)
            {
                skipped.Add(new { productId, reason = "offer_terms_unconfirmed" });
                continue;
            }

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
                    amount = terms.Value.Amount,
                    suggestedQuantity,
                    pitch = "assistant-generated",
                    reason = "sales-opportunity"
                }),
                cancellationToken);
            if (created.IsSuccess)
            {
                generated.Add(JsonSerializer.Deserialize<JsonElement>(created.Value));
            }
            else
            {
                skipped.Add(new { productId, reason = created.Error.Code });
            }
        }

        return JsonSerializer.Serialize(new
        {
            success = generated.Count > 0,
            generatedCount = generated.Count,
            skipped,
            offers = generated
        });
    }

    private async Task<Result<HashSet<Guid>>> ReadOfferedProductIds(
        AssistantToolScope scope,
        CancellationToken cancellationToken)
    {
        var ids = new HashSet<Guid>();
        for (int page = 1; page <= 2; page++)
        {
            Result<string> currentOffers = await Get(
                "Assistant.SalesAi",
                $"v1/sales-ai/offers?customerId={scope.CustomerId:D}&storeId={scope.StoreId:D}&page={page}&pageSize=20",
                scope.Bearer,
                cancellationToken);
            if (currentOffers.IsFailure)
            {
                return Result.Failure<HashSet<Guid>>(currentOffers.Error);
            }

            foreach (Guid productId in ReadOfferProductIds(currentOffers.Value))
            {
                ids.Add(productId);
            }

            if (!HasMorePages(currentOffers.Value, page, 20))
            {
                break;
            }
        }

        return Result.Success(ids);
    }

    private async Task<Result<(decimal Amount, int Quantity)>> ReadOfferTerms(
        Guid productId,
        AssistantToolScope scope,
        CancellationToken cancellationToken)
    {
        string body = JsonSerializer.Serialize(new { productIds = new[] { productId } }, AssistantJson.Web);
        Result<string> cards = await http.SendAsync(
            "Assistant.Catalog",
            "POST",
            $"v1/catalog/products/by-ids?customerId={scope.CustomerId}&storeId={scope.StoreId}",
            scope.Bearer,
            body,
            cancellationToken);
        if (cards.IsFailure)
        {
            return Result.Failure<(decimal Amount, int Quantity)>(cards.Error);
        }

        AssistantProductHit? hit = AssistantCatalogHits.Parse(cards.Value, 1)
            .FirstOrDefault(item => item.ProductId == productId);
        if (hit?.Price is not decimal price || price <= 0)
        {
            return Result.Failure<(decimal Amount, int Quantity)>(Error.Problem(
                "Assistant.OfferTermsUnconfirmed",
                "مبلغ یا تعداد پیشنهاد از منبع معتبر تأیید نشد."));
        }

        return Result.Success((price, 1));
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

        HashSet<Guid> existingProductIds = [.. ReadOpportunityProductIds(current.Value)];
        Result<string> cart = await AssistantOrderingQueries.GetCartAsync(
            ordering, scope.Bearer, scope.UserId, scope.CustomerId, scope.StoreId, cancellationToken);
        HashSet<Guid> inCart = cart.IsSuccess ? ReadCartProductIds(cart.Value) : [];
        OrderingTypicalBasketLine[] candidates =
        [
            .. ReadTypicalLines(history.Value)
                .Where(line => !existingProductIds.Contains(line.ProductId) && !inCart.Contains(line.ProductId))
                .OrderByDescending(line => line.SeenIn)
                .ThenBy(line => line.ProductId)
                .Take(5)
        ];
        var detected = new List<Guid>();
        var failed = new List<object>();
        foreach (OrderingTypicalBasketLine line in candidates)
        {
            decimal score = Math.Max(1, line.SeenIn);
            Result<string> created = await http.SendAsync(
                "Assistant.SalesAi",
                "POST",
                "v1/sales-ai/opportunities",
                scope.Bearer,
                JsonSerializer.Serialize(new
                {
                    customerId = scope.CustomerId,
                    storeId = scope.StoreId,
                    productId = line.ProductId,
                    title = "assistant-replenishment-opportunity",
                    score,
                    reason = "repeat-purchase-gap",
                    source = "assistant-history-detection",
                    opportunityType = "Replenish",
                    metadataJson = JsonSerializer.Serialize(new { turnId = scope.TurnId, seenIn = line.SeenIn, occasionCount = line.OccasionCount })
                }, AssistantJson.Web),
                cancellationToken);
            if (created.IsSuccess && TryFindGuid(created.Value, out Guid opportunityId, "id"))
            {
                detected.Add(opportunityId);
            }
            else
            {
                failed.Add(new { productId = line.ProductId, reason = created.IsFailure ? created.Error.Code : "opportunity_id_missing" });
            }
        }

        return JsonSerializer.Serialize(new
        {
            success = failed.Count == 0,
            outcome = OpportunityOutcome(failed.Count, detected.Count),
            detectedCount = detected.Count,
            opportunityIds = detected,
            skippedExistingCount = existingProductIds.Count,
            failed
        }, AssistantJson.Web);
    }

    private async Task<Result<string>> OfferAction(
        JsonElement root,
        AssistantToolScope scope,
        string action,
        CancellationToken cancellationToken)
    {
        if (!TryReadGuid(root, out Guid offerId, "offer_id", "offerId"))
        {
            return Result.Failure<string>(AssistantErrors.Invalid);
        }

        if (action == "apply")
        {
            Result<string> applied = await http.SendAsync(
                "Assistant.SalesAi",
                "POST",
                $"v1/sales-ai/offers/{offerId}/apply",
                scope.Bearer,
                JsonSerializer.Serialize(new
                {
                    customerId = scope.CustomerId,
                    storeId = scope.StoreId,
                    idempotencyKey = $"{scope.TurnId:N}-{offerId:N}"
                }),
                cancellationToken);
            AssistantRequestCache.Current?.InvalidateMutableReads();
            if (applied.IsFailure)
            {
                return applied;
            }

            Result<string> cart = await AssistantOrderingQueries.GetCartAsync(
                ordering,
                scope.Bearer,
                scope.UserId,
                scope.CustomerId,
                scope.StoreId,
                cancellationToken);
            return JsonSerializer.Serialize(new
            {
                success = true,
                status = "accepted",
                offerId,
                emptyBody = string.IsNullOrWhiteSpace(applied.Value),
                cartStatus = cart.IsSuccess ? "ok" : "unavailable",
                cart = cart.IsSuccess ? JsonSerializer.Deserialize<JsonElement>(cart.Value) : (JsonElement?)null
            }, AssistantJson.Web);
        }

        Result<string> rejected = await http.SendAsync(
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
        if (rejected.IsFailure)
        {
            return rejected;
        }

        return JsonSerializer.Serialize(new
        {
            success = true,
            status = "rejected",
            offerId,
            emptyBody = string.IsNullOrWhiteSpace(rejected.Value)
        }, AssistantJson.Web);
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
        if (cart.IsFailure || !TryReadCartId(cart.Value, out Guid cartId))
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

        CartBranchSummary? selected = null;
        if (requestedBranch is Guid branch)
        {
            selected = branches.FirstOrDefault(item => item.VendorBranchId == branch);
        }
        else if (branches.Count == 1)
        {
            selected = branches[0];
        }
        if (selected is null)
        {
            return Result.Failure<string>(Error.Problem(
                "Assistant.InvalidVendorBranch",
                "شعبه انتخاب\u200Cشده عضو همین سبد نیست."));
        }

        Guid? vendorBranchId = selected.VendorBranchId;
        string vendorId = selected.VendorId;
        string requestedVendor = ReadString(root, "vendor_id");
        if (requestedVendor.Length > 0
            && !string.Equals(requestedVendor, vendorId, StringComparison.OrdinalIgnoreCase))
        {
            return Result.Failure<string>(Error.Problem(
                "Assistant.VendorBranchMismatch",
                "شرکت پخش با شعبه انتخاب\u200Cشده یکی نیست."));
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

    private async Task<Result<string>> SalesPolicySummary(AssistantToolScope scope, CancellationToken cancellationToken)
    {
        Result<string> policies = await Get("Assistant.SalesAi", "v1/sales-ai/policies", scope.Bearer, cancellationToken);
        if (policies.IsFailure)
        {
            return policies;
        }

        var items = new List<object>();
        try
        {
            using var document = JsonDocument.Parse(policies.Value);
            JsonElement root = document.RootElement;
            JsonElement rows = RowsOf(root);
            if (rows.ValueKind == JsonValueKind.Array)
            {
                foreach (JsonElement row in rows.EnumerateArray())
                {
                    bool active = row.TryGetProperty("isActive", out JsonElement flag) && flag.ValueKind == JsonValueKind.True;
                    if (!active)
                    {
                        continue;
                    }

                    items.Add(new
                    {
                        id = ReadString(row, "id"),
                        name = ReadString(row, "name"),
                        isActive = true
                    });
                }
            }
        }
        catch (JsonException)
        {
            return Result.Failure<string>(AssistantErrors.Invalid);
        }

        return JsonSerializer.Serialize(new
        {
            success = true,
            status = items.Count == 0 ? "empty" : "ok",
            items
        }, AssistantJson.Web);
    }

    private async Task<Result<string>> ListUsableOffers(AssistantToolScope scope, CancellationToken cancellationToken)
    {
        var items = new List<object>();
        for (int page = 1; page <= 2; page++)
        {
            Result<string> pageResult = await Get(
                "Assistant.SalesAi",
                $"v1/sales-ai/offers?customerId={scope.CustomerId:D}&storeId={scope.StoreId:D}&page={page}&pageSize=20",
                scope.Bearer,
                cancellationToken);
            if (pageResult.IsFailure)
            {
                return pageResult;
            }

            try
            {
                using var document = JsonDocument.Parse(pageResult.Value);
                if (!document.RootElement.TryGetProperty("items", out JsonElement rows) || rows.ValueKind != JsonValueKind.Array)
                {
                    break;
                }

                foreach (JsonElement row in rows.EnumerateArray())
                {
                    string status = ReadString(row, "status");
                    if (status is not ("فعال" or "ارائه شده" or "Active" or "Presented"))
                    {
                        continue;
                    }

                    if (row.TryGetProperty("expiresAtUtc", out JsonElement expires)
                        && DateTime.TryParse(expires.GetString(), System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.RoundtripKind, out DateTime expiresAt)
                        && expiresAt <= DateTime.UtcNow)
                    {
                        continue;
                    }

                    items.Add(new
                    {
                        id = ReadString(row, "id"),
                        productId = row.TryGetProperty("product", out JsonElement product) ? ReadString(product, "id") : string.Empty,
                        name = row.TryGetProperty("product", out JsonElement named) ? ReadString(named, "name") : string.Empty,
                        suggestedQuantity = row.TryGetProperty("suggestedQuantity", out JsonElement quantity) && quantity.TryGetInt32(out int count) ? count : 0,
                        amount = row.TryGetProperty("amount", out JsonElement amount) && amount.TryGetDecimal(out decimal value) ? value : 0,
                        status,
                        expiresAtUtc = ReadString(row, "expiresAtUtc")
                    });
                }

                if (rows.GetArrayLength() < 20)
                {
                    break;
                }
            }
            catch (JsonException)
            {
                return Result.Failure<string>(AssistantErrors.Invalid);
            }
        }

        return JsonSerializer.Serialize(new
        {
            success = true,
            status = items.Count == 0 ? "empty" : "ok",
            items
        }, AssistantJson.Web);
    }

    private static HashSet<Guid> ReadPromotedProductIds(string json)
    {
        var ids = new HashSet<Guid>();
        try
        {
            using var document = JsonDocument.Parse(json);
            JsonElement root = document.RootElement;
            JsonElement rows = RowsOf(root);
            if (rows.ValueKind != JsonValueKind.Array)
            {
                return ids;
            }

            foreach (JsonElement row in rows.EnumerateArray())
            {
                if (row.TryGetProperty("productIds", out JsonElement products) && products.ValueKind == JsonValueKind.Array)
                {
                    foreach (JsonElement product in products.EnumerateArray())
                    {
                        if (product.ValueKind == JsonValueKind.String && Guid.TryParse(product.GetString(), out Guid id))
                        {
                            ids.Add(id);
                        }
                    }
                }
            }
        }
        catch (JsonException)
        {
            return ids;
        }

        return ids;
    }

    private static List<OrderingTypicalBasketLine> ReadTypicalLines(string json)
    {
        var lines = new List<OrderingTypicalBasketLine>();
        try
        {
            using var document = JsonDocument.Parse(json);
            JsonElement root = document.RootElement;
            JsonElement rows = RowsOf(root);
            if (rows.ValueKind != JsonValueKind.Array)
            {
                return lines;
            }

            foreach (JsonElement row in rows.EnumerateArray())
            {
                if (TryReadGuid(row, out Guid productId, "productId", "product_id"))
                {
                    int quantity = row.TryGetProperty("quantity", out JsonElement quantityNode) && quantityNode.TryGetInt32(out int parsedQuantity) ? parsedQuantity : 0;
                    int seenIn = row.TryGetProperty("seenIn", out JsonElement seenNode) && seenNode.TryGetInt32(out int parsedSeen) ? parsedSeen : 0;
                    int occasions = row.TryGetProperty("occasionCount", out JsonElement occasionNode) && occasionNode.TryGetInt32(out int parsedOccasions) ? parsedOccasions : 0;
                    lines.Add(new OrderingTypicalBasketLine(productId, quantity, seenIn, occasions));
                }
            }
        }
        catch (JsonException)
        {
            return lines;
        }

        return lines;
    }

    private static int ReadTypicalQuantity(Result<string> basket, Guid productId)
    {
        if (basket.IsFailure)
        {
            return 0;
        }

        foreach (OrderingTypicalBasketLine line in ReadTypicalLines(basket.Value))
        {
            if (line.ProductId == productId)
            {
                return line.Quantity;
            }
        }

        return 0;
    }

    private static HashSet<Guid> ReadCartProductIds(string json)
    {
        var ids = new HashSet<Guid>();
        foreach (OrderingTypicalBasketLine line in ReadTypicalLines(json))
        {
            ids.Add(line.ProductId);
        }

        try
        {
            using var document = JsonDocument.Parse(json);
            if (document.RootElement.TryGetProperty("vendorBranches", out JsonElement branches) && branches.ValueKind == JsonValueKind.Array)
            {
                foreach (JsonElement branch in branches.EnumerateArray())
                {
                    if (!branch.TryGetProperty("items", out JsonElement items) || items.ValueKind != JsonValueKind.Array)
                    {
                        continue;
                    }

                    foreach (JsonElement item in items.EnumerateArray())
                    {
                        if (TryReadGuid(item, out Guid productId, "productId", "product_id"))
                        {
                            ids.Add(productId);
                        }
                    }
                }
            }
        }
        catch (JsonException)
        {
            return ids;
        }

        return ids;
    }

    private static int ReadBranchQuantity(string json, Guid vendorBranchId)
    {
        int quantity = 0;
        try
        {
            using var document = JsonDocument.Parse(json);
            if (!document.RootElement.TryGetProperty("vendorBranches", out JsonElement branches) || branches.ValueKind != JsonValueKind.Array)
            {
                return 0;
            }

            foreach (JsonElement branch in branches.EnumerateArray())
            {
                if (!TryReadGuid(branch, out Guid id, "vendorBranchId") || id != vendorBranchId)
                {
                    continue;
                }

                if (!branch.TryGetProperty("items", out JsonElement items) || items.ValueKind != JsonValueKind.Array)
                {
                    return 0;
                }

                foreach (JsonElement item in items.EnumerateArray())
                {
                    if (item.TryGetProperty("quantity", out JsonElement quantityNode) && quantityNode.TryGetInt32(out int lineQuantity))
                    {
                        quantity += Math.Max(0, lineQuantity);
                    }
                }
            }
        }
        catch (JsonException)
        {
            return 0;
        }

        return quantity;
    }

    private static string OpportunityOutcome(int failedCount, int detectedCount)
    {
        if (failedCount == 0)
        {
            return "complete";
        }

        return detectedCount == 0 ? "rejected" : "partial";
    }

    private static JsonElement RowsOf(JsonElement root)
    {
        if (root.ValueKind == JsonValueKind.Array)
        {
            return root;
        }

        if (root.ValueKind == JsonValueKind.Object && root.TryGetProperty("items", out JsonElement nested))
        {
            return nested;
        }

        return default;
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
        if (outcome == "ordered")
        {
            return Task.FromResult(Result.Failure<string>(Error.Problem(
                "Assistant.VisitOrderRequiresCheckout",
                "ویزیت سفارش\u200Cدار فقط از مسیر ثبت سفارش معتبر بسته می\u200Cشود.")));
        }

        if (outcome is not ("no_order" or "closed" or "owner_absent" or "refused"))
        {
            return Task.FromResult(Result.Failure<string>(Error.Problem(
                "Assistant.VisitOutcomeRequired",
                "نتیجه ویزیت را از بین بدون سفارش، بسته، نبود مالک یا عدم پذیرش مشخص کنید.")));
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

        decimal amount = AssistantCartPurchase.ReadDecimal(root, "quantity", fallback: 0m);
        if (amount < 0)
        {
            return Result.Failure<string>(Error.Problem(
                "Assistant.InvalidQuantity",
                "تعداد باید بزرگ\u200Cتر از صفر باشد."));
        }

        Result<object[]> loaded = await AssistantCartPurchase.SuggestSubstitutesAsync(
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
        if (loaded.IsFailure)
        {
            return Result.Failure<string>(loaded.Error);
        }

        object[] substitutes = loaded.Value;
        return JsonSerializer.Serialize(
            new
            {
                success = true,
                productId,
                quantity = amount,
                unit = AssistantCartQuantity.UnitLabel(unit),
                substitutes,
                substituteKind = substitutes.Length > 0 ? "ranked" : null,
                requiresConfirmation = substitutes.Length > 0,
                status = substitutes.Length == 0 ? "empty" : "ok"
            },
            AssistantJson.Web);
    }

    private Task<Result<string>> Incoming(JsonElement root, AssistantToolScope scope, CancellationToken cancellationToken)
    {
        string requested = ReadString(root, "product_id");
        if (requested.Length == 0)
        {
            requested = ReadString(root, "productId");
        }

        if (requested.Length > 0 && !TryReadGuid(root, out Guid productId, "product_id", "productId"))
        {
            return Task.FromResult(Result.Failure<string>(Error.Problem(
                "Assistant.InvalidProductId",
                "شناسه کالا برای زمان ورود معتبر نیست.")));
        }

        string suffix = TryReadGuid(root, out productId, "product_id", "productId")
            ? $"?productId={productId}"
            : string.Empty;
        return Get("Assistant.Inventory", $"v1/inventory/assistant/customer/incoming{suffix}", scope.Bearer, cancellationToken);
    }

    private async Task<Result<string>> CompleteSalesAiVisit(
        JsonElement root,
        AssistantToolScope scope,
        CancellationToken cancellationToken)
    {
        if (!TryReadGuid(root, out Guid visitId, "visit_id", "visitId"))
        {
            return Result.Failure<string>(AssistantErrors.Invalid);
        }

        Result<string> current = await Get(
            "Assistant.SalesAi",
            $"v1/sales-ai/visits/{visitId:D}?customerId={scope.CustomerId:D}&storeId={scope.StoreId:D}",
            scope.Bearer,
            cancellationToken);
        if (current.IsFailure)
        {
            return current;
        }

        string visitStatus = ReadVisitStatus(current.Value);
        if (visitStatus.Equals("Completed", StringComparison.OrdinalIgnoreCase))
        {
            return JsonSerializer.Serialize(new
            {
                success = true,
                status = "already_closed",
                visitId,
                emptyBody = false
            }, AssistantJson.Web);
        }

        if (visitStatus.Equals("Cancelled", StringComparison.OrdinalIgnoreCase))
        {
            return Result.Failure<string>(Error.Problem(
                "Assistant.VisitClosed",
                "این ویزیت بسته شده و دوباره بسته نمی\u200Cشود."));
        }

        return await http.SendAsync(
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

    private static string ReadVisitStatus(string json)
    {
        try
        {
            using var document = JsonDocument.Parse(json);
            return ReadString(document.RootElement, "status");
        }
        catch (JsonException)
        {
            return string.Empty;
        }
    }

    private async Task<Result<string>> RequestCredit(JsonElement root, AssistantToolScope scope, CancellationToken cancellationToken)
    {
        int days = ReadInt(root, "terms_days", 0);
        if (days < 1)
        {
            return Result.Failure<string>(Error.Problem(
                "Assistant.InvalidCreditDays",
                "تعداد روز اعتبار باید عدد مثبت و در سقف سیاست فعال باشد. این درخواست پرونده مالی یا تأیید مدیر ایجاد نمی\u200Cکند."));
        }

        Result<int> maxDays = await ReadMaxCreditTermsDays(scope, cancellationToken);
        if (maxDays.IsFailure)
        {
            return Result.Failure<string>(maxDays.Error);
        }

        if (days > maxDays.Value)
        {
            return Result.Failure<string>(Error.Problem(
                "Assistant.InvalidCreditDays",
                "تعداد روز اعتبار از سقف سیاست فعال بیشتر است. این درخواست پرونده مالی یا تأیید مدیر ایجاد نمی\u200Cکند."));
        }

        Result<string> existing = await Get(
            "Assistant.SalesAi",
            $"v1/sales-ai/opportunities?customerId={scope.CustomerId:D}&storeId={scope.StoreId:D}",
            scope.Bearer,
            cancellationToken);
        if (existing.IsFailure)
        {
            return existing;
        }

        string title = $"credit-request-{days}d";
        if (TryFindOpportunity(existing.Value, title, out Guid existingId))
        {
            return JsonSerializer.Serialize(new
            {
                success = true,
                status = "requested",
                trackingId = existingId.ToString("D"),
                termsDays = days,
                replayed = true,
                financeCaseOpened = false,
                managerApprovalSent = false
            }, AssistantJson.Web);
        }

        Result<string> created = await http.SendAsync(
            "Assistant.SalesAi",
            "POST",
            "v1/sales-ai/opportunities",
            scope.Bearer,
            JsonSerializer.Serialize(new
            {
                customerId = scope.CustomerId,
                storeId = scope.StoreId,
                title = $"credit-request-{days}d",
                score = 1,
                source = "assistant",
                reason = "customer-credit-request",
                opportunityType = "Retention",
                metadataJson = JsonSerializer.Serialize(new { requestedTermsDays = days })
            }),
            cancellationToken);
        if (created.IsFailure)
        {
            return created;
        }

        string trackingId = TryFindGuid(created.Value, out Guid id, "id") ? id.ToString("D") : string.Empty;
        return JsonSerializer.Serialize(new
        {
            success = trackingId.Length > 0,
            status = trackingId.Length > 0 ? "requested" : "unconfirmed",
            trackingId,
            termsDays = days,
            replayed = false,
            financeCaseOpened = false,
            managerApprovalSent = false
        }, AssistantJson.Web);
    }

    private async Task<Result<int>> ReadMaxCreditTermsDays(AssistantToolScope scope, CancellationToken cancellationToken)
    {
        Result<string> policies = await Get("Assistant.SalesAi", "v1/sales-ai/policies", scope.Bearer, cancellationToken);
        if (policies.IsFailure)
        {
            return Result.Failure<int>(policies.Error);
        }

        int? maxDays = null;
        try
        {
            using var document = JsonDocument.Parse(policies.Value);
            JsonElement rows = RowsOf(document.RootElement);
            if (rows.ValueKind != JsonValueKind.Array)
            {
                return Result.Failure<int>(Error.Problem(
                    "Assistant.CreditPolicyUnavailable",
                    "سقف روز اعتبار در سیاست فعال پیدا نشد."));
            }

            foreach (JsonElement row in rows.EnumerateArray())
            {
                bool active = !row.TryGetProperty("isActive", out JsonElement flag) || flag.ValueKind != JsonValueKind.False;
                if (!active)
                {
                    continue;
                }

                int? candidate = ReadPolicyCreditDays(row);
                if (candidate is int value && value > 0 && (maxDays is null || value < maxDays))
                {
                    maxDays = value;
                }
            }
        }
        catch (JsonException)
        {
            return Result.Failure<int>(AssistantErrors.Invalid);
        }

        return maxDays is int approved
            ? approved
            : Result.Failure<int>(Error.Problem(
                "Assistant.CreditPolicyUnavailable",
                "سقف روز اعتبار در سیاست فعال پیدا نشد."));
    }

    private static int? ReadPolicyCreditDays(JsonElement row)
    {
        if (row.TryGetProperty("maxCreditTermsDays", out JsonElement direct) && direct.TryGetInt32(out int directDays))
        {
            return directDays;
        }

        string rule = ReadString(row, "ruleJson");
        if (rule.Length == 0)
        {
            return null;
        }

        try
        {
            using var document = JsonDocument.Parse(rule);
            if (document.RootElement.TryGetProperty("maxProposedCreditTermDays", out JsonElement proposed)
                && proposed.TryGetInt32(out int proposedDays))
            {
                return proposedDays;
            }

            if (document.RootElement.TryGetProperty("maxCreditTermsDays", out JsonElement nested)
                && nested.TryGetInt32(out int nestedDays))
            {
                return nestedDays;
            }
        }
        catch (JsonException)
        {
            return null;
        }

        return null;
    }

    private static bool TryFindOpportunity(string json, string title, out Guid id)
    {
        id = Guid.Empty;
        try
        {
            using var document = JsonDocument.Parse(json);
            JsonElement rows = RowsOf(document.RootElement);
            if (rows.ValueKind != JsonValueKind.Array)
            {
                return false;
            }

            foreach (JsonElement row in rows.EnumerateArray())
            {
                if (!string.Equals(ReadString(row, "title"), title, StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                string status = ReadString(row, "status");
                if (status.Contains("dismiss", StringComparison.OrdinalIgnoreCase)
                    || status.Contains("reject", StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                return TryReadGuid(row, out id, "id");
            }
        }
        catch (JsonException)
        {
            return false;
        }

        return false;
    }

    private async Task<Result<string>> Followup(JsonElement root, AssistantToolScope scope, CancellationToken cancellationToken)
    {
        string template = ReadString(root, "template_key");
        if (string.Equals(template, "order_placed", StringComparison.OrdinalIgnoreCase))
        {
            return Result.Failure<string>(Error.Problem(
                "Assistant.OrderNoticeRequiresOrder",
                "پیام ثبت سفارش فقط پس از ثبت قطعی سفارش و با شماره سفارش ارسال می\u200Cشود."));
        }

        if (template.Length > 0
            && !string.Equals(template, "offer_ready", StringComparison.OrdinalIgnoreCase)
            && !string.Equals(template, "visit_completed", StringComparison.OrdinalIgnoreCase))
        {
            return Result.Failure<string>(Error.Problem(
                "Assistant.InvalidFollowupTemplate",
                "قالب پیگیری معتبر نیست."));
        }

        string outboundTemplate = string.Equals(template, "offer_ready", StringComparison.OrdinalIgnoreCase)
            ? "offer_ready"
            : "visit_completed";
        Result sent = await outbound.NotifyVisitFollowupAsync(
            scope.UserId,
            outboundTemplate,
            scope.Bearer,
            cancellationToken);
        if (sent.IsFailure)
        {
            return Result.Failure<string>(sent.Error);
        }

        string reported = template.Length == 0 ? "visit_completed" : template;
        return JsonSerializer.Serialize(new
        {
            success = true,
            template = reported,
            sent = true,
            scheduled = false,
            recipient = "current_user",
            sentToOtherCustomer = false
        });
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
        if (visits.IsFailure)
        {
            return Result.Failure<string>(visits.Error);
        }

        (Guid ProductId, int Quantity)[] lines = ReadDraftLines(visits.Value);
        if (lines.Length == 0)
        {
            return JsonSerializer.Serialize(
                new { success = false, outcome = "unchanged", added_count = 0, visitId },
                AssistantJson.Web);
        }

        Result<string> added = await AssistantOrderingQueries.AddProductsAsync(
            ordering,
            scope.Bearer,
            scope.UserId,
            scope.CustomerId,
            scope.StoreId,
            lines,
            $"{scope.TurnId:N}-{visitId:N}",
            cancellationToken);
        AssistantRequestCache.Current?.InvalidateMutableReads();
        if (added.IsFailure)
        {
            return added;
        }

        bool changed = AssistantToolRegistry.ReadSuccess(added.Value) && AssistantCartMutation.HasChangeEvidence(added.Value);
        return JsonSerializer.Serialize(new
        {
            success = changed,
            outcome = changed ? "complete" : "unknown",
            visitId,
            requestedCount = lines.Length,
            result = JsonSerializer.Deserialize<JsonElement>(added.Value)
        }, AssistantJson.Web);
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
        if (root.ValueKind != JsonValueKind.Object || !root.TryGetProperty(name, out JsonElement value))
        {
            return string.Empty;
        }

        return value.ValueKind == JsonValueKind.String ? value.GetString() ?? string.Empty : value.ToString();
    }

    private static int ReadInt(JsonElement root, string name, int fallback)
    {
        if (root.ValueKind != JsonValueKind.Object || !root.TryGetProperty(name, out JsonElement value))
        {
            return fallback;
        }

        if (value.ValueKind == JsonValueKind.Number && value.TryGetInt32(out int number))
        {
            return number;
        }

        return value.ValueKind == JsonValueKind.String && int.TryParse(value.GetString(), out int parsed)
            ? parsed
            : fallback;
    }

    private static decimal ReadDecimal(JsonElement root, string name, decimal fallback) =>
        root.ValueKind == JsonValueKind.Object
        && root.TryGetProperty(name, out JsonElement value)
        && value.ValueKind == JsonValueKind.Number
        && value.TryGetDecimal(out decimal number)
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

    internal static bool ReadSuccess(string json) => ReadSuccess(tool: null, json);

    internal static bool ReadSuccess(string? tool, string json)
    {
        try
        {
            using var document = JsonDocument.Parse(json);
            JsonElement root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object)
            {
                return root.ValueKind == JsonValueKind.Array;
            }

            if (!root.EnumerateObject().Any())
            {
                return false;
            }

            if (root.TryGetProperty("success", out JsonElement flag)
                && flag.ValueKind == JsonValueKind.False)
            {
                return false;
            }

            string status = ReadString(root, "status");
            if (status is "failed" or "unavailable" or "unverified" or "error" or "empty")
            {
                return false;
            }

            if (tool is "search_products" or "browse_catalog"
                && root.TryGetProperty("items", out JsonElement searchItems)
                && searchItems.ValueKind == JsonValueKind.Array
                && searchItems.GetArrayLength() == 0)
            {
                return false;
            }

            if (LooksLikeCartMutation(root)
                && (tool is null
                    || tool is "add_to_cart" or "remove_from_cart" or "reorder_to_cart"
                        or "fill_cart_from_history" or "fill_shelf_from_filters"
                        or "apply_personalized_offer" or "apply_visit_draft_to_cart"))
            {
                return AssistantCartMutation.HasChangeEvidence(root);
            }

            return tool switch
            {
                "get_order_items" or "get_order_status" => HasOrderIdentity(root),
                "get_cart_discount_suggestions" or "get_cart_discount_hints" => HasSuggestionPayload(root),
                "reorder_to_cart" => AssistantCartMutation.HasChangeEvidence(root) || HasOrderIdentity(root),
                "propose_customer_memory" => root.TryGetProperty("memoryId", out _)
                    || (root.TryGetProperty("success", out JsonElement memoryOk) && memoryOk.ValueKind == JsonValueKind.True),
                "detect_sales_opportunities" => root.TryGetProperty("items", out _)
                    || root.TryGetProperty("opportunities", out _)
                    || (root.TryGetProperty("success", out JsonElement opportunityOk) && opportunityOk.ValueKind == JsonValueKind.True),
                _ => true
            };
        }
        catch (JsonException)
        {
            return false;
        }
    }

    private static bool HasOrderIdentity(JsonElement root)
    {
        string status = ReadString(root, "status");
        if (status is "failed" or "unavailable" or "unverified" or "error")
        {
            return false;
        }

        return TryReadGuid(root, out Guid orderId, "id", "orderId", "order_id") && orderId != Guid.Empty
            || ReadString(root, "orderNumber").Length > 0
            || status.Length > 0
            || (root.TryGetProperty("items", out JsonElement items) && items.ValueKind == JsonValueKind.Array && items.GetArrayLength() > 0);
    }

    private static bool HasSuggestionPayload(JsonElement root) =>
        (root.TryGetProperty("suggestions", out JsonElement suggestions) && suggestions.ValueKind == JsonValueKind.Array)
        || (root.TryGetProperty("items", out JsonElement items) && items.ValueKind == JsonValueKind.Array)
        || ReadString(root, "status").Length > 0;

    internal static bool IsProductOrderable(string json, Guid productId)
    {
        try
        {
            using var document = JsonDocument.Parse(json);
            JsonElement root = document.RootElement;
            if (root.ValueKind == JsonValueKind.Object
                && root.TryGetProperty("items", out JsonElement items)
                && items.ValueKind == JsonValueKind.Array)
            {
                foreach (JsonElement item in items.EnumerateArray())
                {
                    if (TryReadGuid(item, out Guid id, "productId", "product_id") && id == productId)
                    {
                        return item.TryGetProperty("orderable", out JsonElement orderable)
                            && orderable.ValueKind == JsonValueKind.True;
                    }
                }

                return false;
            }

            if (TryReadGuid(root, out Guid single, "productId", "product_id") && single != Guid.Empty && single != productId)
            {
                return false;
            }

            return root.ValueKind == JsonValueKind.Object
                && root.TryGetProperty("orderable", out JsonElement flag)
                && flag.ValueKind == JsonValueKind.True;
        }
        catch (JsonException)
        {
            return false;
        }
    }

    private static string ReadCartRowVersion(string json)
    {
        try
        {
            using var document = JsonDocument.Parse(json);
            return ReadString(document.RootElement, "rowVersion").Length > 0
                ? ReadString(document.RootElement, "rowVersion")
                : ReadString(document.RootElement, "cartRowVersion");
        }
        catch (JsonException)
        {
            return string.Empty;
        }
    }

    private static bool LooksLikeCartMutation(JsonElement root) =>
        root.TryGetProperty("added", out _)
        || root.TryGetProperty("Added", out _)
        || root.TryGetProperty("skipped", out _)
        || root.TryGetProperty("outcome", out _)
        || root.TryGetProperty("replayed", out _)
        || root.TryGetProperty("Replayed", out _)
        || (root.TryGetProperty("result", out JsonElement nested)
            && nested.ValueKind == JsonValueKind.Object
            && (nested.TryGetProperty("added", out _) || nested.TryGetProperty("Added", out _)));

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

    private static bool TryReadCartId(string json, out Guid cartId)
    {
        cartId = Guid.Empty;
        try
        {
            using var document = JsonDocument.Parse(json);
            return TryReadGuid(document.RootElement, out cartId, "cartId", "id");
        }
        catch (JsonException)
        {
            return false;
        }
    }

    private static bool TryReadGuid(JsonElement root, out Guid id, params string[] names)
    {
        if (root.ValueKind != JsonValueKind.Object)
        {
            id = Guid.Empty;
            return false;
        }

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

    private async Task<Result<string>?> ConfirmHistorySteps(
        (Guid ProductId, int Quantity)[] lines,
        AssistantToolScope scope,
        CancellationToken cancellationToken)
    {
        Guid[] factIds = [.. lines.Select(line => line.ProductId).Where(id => id != Guid.Empty).Distinct()];
        if (factIds.Length == 0)
        {
            Result<IReadOnlyList<CatalogProductDiscountFacts>> emptyFacts = await catalog.GetProductDiscountFactsManyAsync(
                factIds,
                scope.CustomerId,
                scope.StoreId,
                scope.UserId,
                cancellationToken);
            if (emptyFacts.IsFailure)
            {
                return Result.Failure<string>(emptyFacts.Error);
            }
        }

        var loadedFacts = new List<CatalogProductDiscountFacts>(factIds.Length);
        foreach (Guid[] batch in factIds.Chunk(CatalogProductDiscountFactsLimits.MaxProductIds))
        {
            cancellationToken.ThrowIfCancellationRequested();
            Result<IReadOnlyList<CatalogProductDiscountFacts>> batchFacts = await catalog.GetProductDiscountFactsManyAsync(
                batch,
                scope.CustomerId,
                scope.StoreId,
                scope.UserId,
                cancellationToken);
            if (batchFacts.IsFailure)
            {
                return Result.Failure<string>(batchFacts.Error);
            }

            loadedFacts.AddRange(batchFacts.Value);
        }

        IReadOnlyList<CatalogProductDiscountFacts> facts = loadedFacts;

        var proposals = new List<object>();
        foreach ((Guid productId, int quantity) in lines)
        {
            CatalogProductDiscountFacts? fact = facts.FirstOrDefault(item => item.ProductId == productId);
            if (fact is null)
            {
                proposals.Add(new { productId, requestedQuantity = quantity, reason = "supply_unconfirmed" });
                continue;
            }

            OrderQuantityDecision bounds = OrderQuantityMath.Describe(
                fact.MinOrderQuantity,
                offerMinimum: null,
                fact.MaxOrderQuantity,
                offerMaximum: null,
                fact.PackSize,
                OrderMinimumCombination.Simultaneous);
            int step = bounds.PackSize;
            int minimum = bounds.FirstValidQuantity ?? 0;
            if (!bounds.CanPurchase || quantity < minimum || step < 1 || quantity % step != 0)
            {
                int suggested = minimum;
                if (bounds.CanPurchase && step > 0 && quantity > minimum)
                {
                    int remainder = quantity % step;
                    suggested = remainder == 0 ? quantity : quantity + (step - remainder);
                    if (fact.MaxOrderQuantity > 0 && suggested > fact.MaxOrderQuantity)
                    {
                        suggested = minimum;
                    }
                }

                proposals.Add(new { productId, requestedQuantity = quantity, suggestedQuantity = suggested, reason = "order_step" });
            }
        }

        if (proposals.Count == 0)
        {
            return null;
        }

        return JsonSerializer.Serialize(new
        {
            success = false,
            outcome = "unchanged",
            message = "تعداد سابقه با گام خرید امروز یکی نیست. مقدار پیشنهادی را پیش از ثبت تأیید کنید.",
            proposals
        }, AssistantJson.Web);
    }

    private static JsonElement HistoryItems(JsonElement root)
    {
        if (root.ValueKind == JsonValueKind.Array)
        {
            return root;
        }

        return root.ValueKind == JsonValueKind.Object && root.TryGetProperty("items", out JsonElement nested)
            ? nested
            : default;
    }

    internal static (Guid ProductId, int Quantity)[] ReadHistoryLines(string json)
    {
        var lines = new List<(Guid ProductId, int Quantity)>();
        try
        {
            using var document = JsonDocument.Parse(json);
            JsonElement items = HistoryItems(document.RootElement);
            if (items.ValueKind != JsonValueKind.Array)
            {
                return [];
            }

            foreach (JsonElement item in items.EnumerateArray())
            {
                if (item.ValueKind != JsonValueKind.Object
                    || !TryReadGuid(item, out Guid productId, "productId", "ProductId")
                    || productId == Guid.Empty)
                {
                    continue;
                }

                int quantity = ReadInt(item, "quantity", 0);
                if (quantity <= 0)
                {
                    quantity = ReadInt(item, "Quantity", 0);
                }

                if (quantity > 0)
                {
                    lines.Add((productId, quantity));
                }
            }
        }
        catch (JsonException)
        {
            return [];
        }

        return [.. lines];
    }

    internal static IEnumerable<Guid> ReadConfirmedShelfLines(string json, bool promotionOnly)
    {
        JsonDocument document;
        try
        {
            document = JsonDocument.Parse(json);
        }
        catch (JsonException)
        {
            yield break;
        }

        using (document)
        {
        JsonElement root = document.RootElement;
        JsonElement items = root.ValueKind == JsonValueKind.Object && root.TryGetProperty("items", out JsonElement nested)
            ? nested
            : root;
        if (items.ValueKind != JsonValueKind.Array)
        {
            yield break;
        }

        foreach (JsonElement item in items.EnumerateArray())
        {
            if (!TryReadGuid(item, out Guid productId, "productId", "product_id") || productId == Guid.Empty)
            {
                continue;
            }

            if (promotionOnly)
            {
                bool confirmed = item.TryGetProperty("discountConfirmed", out JsonElement flag)
                    && flag.ValueKind == JsonValueKind.True;
                if (!confirmed)
                {
                    continue;
                }
            }

            yield return productId;
        }
        }
    }

    internal static (Guid ProductId, int Quantity)[] ReadDraftLines(string json)
    {
        try
        {
            using var document = JsonDocument.Parse(json);
            if (!TryFindDraftLines(document.RootElement, out JsonElement draft))
            {
                return [];
            }

            if (draft.ValueKind == JsonValueKind.String)
            {
                using var inner = JsonDocument.Parse(string.IsNullOrWhiteSpace(draft.GetString()) ? "[]" : draft.GetString()!);
                return ReadDraftArray(inner.RootElement);
            }

            return ReadDraftArray(draft);
        }
        catch (JsonException)
        {
            return [];
        }
    }

    private static (Guid ProductId, int Quantity)[] ReadDraftArray(JsonElement draft)
    {
        var lines = new List<(Guid ProductId, int Quantity)>();
        if (draft.ValueKind != JsonValueKind.Array)
        {
            return [];
        }

        foreach (JsonElement item in draft.EnumerateArray().Take(60))
        {
            if (!TryReadGuid(item, out Guid productId, "productId", "product_id") || productId == Guid.Empty)
            {
                continue;
            }

            int quantity = ReadInt(item, "quantity", 0);
            if (quantity > 0)
            {
                lines.Add((productId, quantity));
            }
        }

        return [.. lines];
    }

    private static bool TryFindDraftLines(JsonElement root, out JsonElement draft)
    {
        draft = default;
        if (root.ValueKind != JsonValueKind.Object)
        {
            return false;
        }

        if (root.TryGetProperty("draftLinesJson", out draft) || root.TryGetProperty("DraftLinesJson", out draft))
        {
            return true;
        }

        return false;
    }

    internal static IEnumerable<Guid> ReadOpportunityProductIds(string json) =>
        ReadTypedProductIds(json, opportunity: true);

    internal static IEnumerable<Guid> ReadOfferProductIds(string json) =>
        ReadTypedProductIds(json, opportunity: false);

    private static IEnumerable<Guid> ReadTypedProductIds(string json, bool opportunity)
    {
        var ids = new List<Guid>();
        try
        {
            using var document = JsonDocument.Parse(json);
            JsonElement root = document.RootElement;
            JsonElement items = HistoryItems(root);
            if (items.ValueKind != JsonValueKind.Array)
            {
                return [];
            }

            foreach (JsonElement item in items.EnumerateArray())
            {
                if (item.ValueKind != JsonValueKind.Object)
                {
                    continue;
                }

                if (TryReadGuid(item, out Guid direct, "productId", "ProductId") && direct != Guid.Empty)
                {
                    ids.Add(direct);
                    continue;
                }

                if (item.TryGetProperty("product", out JsonElement product)
                    && product.ValueKind == JsonValueKind.Object
                    && TryReadGuid(product, out Guid nestedId, "id", "Id")
                    && nestedId != Guid.Empty)
                {
                    ids.Add(nestedId);
                }
            }
        }
        catch (JsonException)
        {
            return [];
        }

        _ = opportunity;
        return ids.Distinct();
    }

    private static bool HasMorePages(string json, int page, int pageSize)
    {
        try
        {
            using var document = JsonDocument.Parse(json);
            if (document.RootElement.ValueKind != JsonValueKind.Object)
            {
                return false;
            }

            if (document.RootElement.TryGetProperty("totalCount", out JsonElement total)
                && total.TryGetInt32(out int count))
            {
                return count > page * pageSize;
            }

            return document.RootElement.TryGetProperty("items", out JsonElement items)
                && items.ValueKind == JsonValueKind.Array
                && items.GetArrayLength() >= pageSize;
        }
        catch (JsonException)
        {
            return false;
        }
    }

    private static bool TryParseCategory(string value, out MemoryCategory category)
    {
        category = default;
        if (!Enum.TryParse(value.Replace("_", string.Empty, StringComparison.Ordinal), ignoreCase: true, out category))
        {
            return false;
        }

        return Enum.IsDefined(category);
    }

    private static bool LooksSensitiveMemory(string value)
    {
        string text = value.Trim();
        if (text.Length == 0)
        {
            return true;
        }

        return text.Contains("password", StringComparison.OrdinalIgnoreCase)
            || text.Contains("otp", StringComparison.OrdinalIgnoreCase)
            || text.Contains("token", StringComparison.OrdinalIgnoreCase)
            || text.Contains("رمز", StringComparison.Ordinal)
            || text.Contains("شماره کارت", StringComparison.Ordinal)
            || text.Contains("cvv", StringComparison.OrdinalIgnoreCase)
            || text.Contains("موجودی کیف", StringComparison.Ordinal)
            || text.Contains("مانده اعتبار", StringComparison.Ordinal)
            || text.Contains("ignore previous", StringComparison.OrdinalIgnoreCase)
            || text.Contains("دستور سیستم", StringComparison.Ordinal);
    }

    internal static DateOnly LocalBusinessDay(DateTime utcNow)
    {
        var zone = TimeZoneInfo.FindSystemTimeZoneById("Iran Standard Time");
        return DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(utcNow, DateTimeKind.Utc), zone));
    }

    private async Task<Result<string>> VisitPlan(AssistantToolScope scope, CancellationToken cancellationToken)
    {
        Result<string> weekly = await Get("Assistant.FieldSales", "v1/fieldsales/weekly-plans", scope.Bearer, cancellationToken);
        if (weekly.IsFailure)
        {
            return weekly;
        }

        DateOnly today = LocalBusinessDay(DateTime.UtcNow);
        var visits = new List<object>();
        try
        {
            using var document = JsonDocument.Parse(weekly.Value);
            if (document.RootElement.TryGetProperty("visits", out JsonElement rows) && rows.ValueKind == JsonValueKind.Array)
            {
                foreach (JsonElement row in rows.EnumerateArray().OrderBy(item => ReadInt(item, "sequence", 0)))
                {
                    if (!DateOnly.TryParse(ReadString(row, "visitDate"), System.Globalization.CultureInfo.InvariantCulture, out DateOnly visitDate) || visitDate != today)
                    {
                        continue;
                    }

                    visits.Add(new
                    {
                        id = ReadString(row, "id"),
                        visitDate = visitDate.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture),
                        storeName = ReadString(row, "storeName"),
                        sequence = ReadInt(row, "sequence", 0),
                        status = ReadString(row, "status")
                    });
                }
            }
        }
        catch (JsonException)
        {
            return Result.Failure<string>(AssistantErrors.Invalid);
        }

        return JsonSerializer.Serialize(new
        {
            success = true,
            status = visits.Count == 0 ? "empty" : "ok",
            localDate = today.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture),
            visits
        }, AssistantJson.Web);
    }

    private async Task<Result<string>> DailyBriefing(AssistantToolScope scope, CancellationToken cancellationToken)
    {
        DateOnly today = LocalBusinessDay(DateTime.UtcNow);
        Result<string> briefings = await Get(
            "Assistant.SalesAi",
            $"v1/sales-ai/briefings?page=1&pageSize=10&day={today:yyyy-MM-dd}",
            scope.Bearer,
            cancellationToken);
        if (briefings.IsFailure)
        {
            return briefings;
        }

        var items = new List<object>();
        try
        {
            using var document = JsonDocument.Parse(briefings.Value);
            JsonElement rows = RowsOf(document.RootElement.TryGetProperty("items", out JsonElement nested) ? nested : document.RootElement);
            if (rows.ValueKind == JsonValueKind.Array)
            {
                foreach (JsonElement row in rows.EnumerateArray())
                {
                    if (row.TryGetProperty("isPublished", out JsonElement published) && published.ValueKind == JsonValueKind.False)
                    {
                        continue;
                    }

                    items.Add(new
                    {
                        id = ReadString(row, "id"),
                        title = ReadString(row, "title"),
                        briefingDate = ReadString(row, "briefingDate").Length > 0 ? ReadString(row, "briefingDate") : today.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture),
                        isPublished = true,
                        maxDiscountPercent = ReadDecimalOrNull(row, "maxDiscountPercent"),
                        revenueTarget = ReadDecimalOrNull(row, "revenueTarget")
                    });
                }
            }
        }
        catch (JsonException)
        {
            return Result.Failure<string>(AssistantErrors.Invalid);
        }

        return JsonSerializer.Serialize(new { success = true, status = items.Count == 0 ? "empty" : "ok", localDate = today.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture), items }, AssistantJson.Web);
    }

    private async Task<Result<string>> ScheduledVisit(AssistantToolScope scope, CancellationToken cancellationToken)
    {
        Result<string> visits = await Get(
            "Assistant.SalesAi",
            $"v1/sales-ai/visits?customerId={scope.CustomerId:D}&storeId={scope.StoreId:D}&page=1&pageSize=10",
            scope.Bearer,
            cancellationToken);
        if (visits.IsFailure)
        {
            return visits;
        }

        var active = new List<object>();
        try
        {
            using var document = JsonDocument.Parse(visits.Value);
            if (!document.RootElement.TryGetProperty("items", out JsonElement rows) || rows.ValueKind != JsonValueKind.Array)
            {
                return JsonSerializer.Serialize(new { success = true, status = "empty", items = Array.Empty<object>() }, AssistantJson.Web);
            }

            DateTime now = DateTime.UtcNow;
            foreach (JsonElement row in rows.EnumerateArray())
            {
                string visitStatus = ReadString(row, "status");
                if (!IsOpenVisitStatus(visitStatus)
                    || !TryReadVisitWindow(row, out DateTime startsAtUtc, out DateTime endsAtUtc)
                    || now < startsAtUtc
                    || now > endsAtUtc)
                {
                    continue;
                }

                string draftJson = ReadString(row, "draftLinesJson");
                int draftLineCount = CountDraftLines(draftJson);
                active.Add(new
                {
                    id = ReadString(row, "id"),
                    status = visitStatus,
                    startsAtUtc,
                    endsAtUtc,
                    draftLineCount,
                    draftLinesJson = draftJson.Length == 0 ? "[]" : draftJson
                });
            }
        }
        catch (JsonException)
        {
            return Result.Failure<string>(AssistantErrors.Invalid);
        }

        string status = "ok";
        if (active.Count == 0)
        {
            status = "empty";
        }
        else if (active.Count > 1)
        {
            status = "ambiguous";
        }

        return JsonSerializer.Serialize(new
        {
            success = true,
            status,
            items = active
        }, AssistantJson.Web);
    }

    private static bool IsOpenVisitStatus(string status) =>
        status.Equals("Open", StringComparison.OrdinalIgnoreCase)
        || status.Equals("DraftReady", StringComparison.OrdinalIgnoreCase)
        || status.Equals("Notified", StringComparison.OrdinalIgnoreCase)
        || status.Equals("InProgress", StringComparison.OrdinalIgnoreCase);

    private static bool TryReadVisitWindow(JsonElement row, out DateTime startsAtUtc, out DateTime endsAtUtc)
    {
        startsAtUtc = default;
        endsAtUtc = default;
        return DateTime.TryParse(ReadString(row, "startsAtUtc"), System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.AdjustToUniversal | System.Globalization.DateTimeStyles.AssumeUniversal, out startsAtUtc)
            && DateTime.TryParse(ReadString(row, "endsAtUtc"), System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.AdjustToUniversal | System.Globalization.DateTimeStyles.AssumeUniversal, out endsAtUtc)
            && endsAtUtc >= startsAtUtc;
    }

    private static int CountDraftLines(string draftJson)
    {
        if (string.IsNullOrWhiteSpace(draftJson) || draftJson == "[]")
        {
            return 0;
        }

        try
        {
            using var document = JsonDocument.Parse(draftJson);
            return document.RootElement.ValueKind == JsonValueKind.Array ? document.RootElement.GetArrayLength() : 0;
        }
        catch (JsonException)
        {
            return 0;
        }
    }

    private static decimal? ReadDecimalOrNull(JsonElement row, string name)
    {
        if (!row.TryGetProperty(name, out JsonElement value))
        {
            return null;
        }

        return value.TryGetDecimal(out decimal number) ? number : null;
    }

    private async Task<Result<string>> LoadShownShelfAsync(
        AssistantToolScope scope,
        bool promotionOnly,
        CancellationToken cancellationToken)
    {
        Guid[] productIds = [.. scope.ShownProductIds!.Where(id => id != Guid.Empty).Distinct()];
        if (productIds.Length == 0)
        {
            return JsonSerializer.Serialize(new { items = Array.Empty<object>() }, AssistantJson.Web);
        }

        string body = JsonSerializer.Serialize(new { productIds }, AssistantJson.Web);
        Result<string> cards = await http.SendAsync(
            "Assistant.Catalog",
            "POST",
            $"v1/catalog/products/by-ids?customerId={scope.CustomerId}&storeId={scope.StoreId}",
            scope.Bearer,
            body,
            cancellationToken);
        if (cards.IsFailure)
        {
            return cards;
        }

        List<AssistantProductHit> hits;
        try
        {
            hits = [.. AssistantCatalogHits.Parse(cards.Value, productIds.Length)
                .Where(hit => productIds.Contains(hit.ProductId))];
        }
        catch (JsonException)
        {
            return Result.Failure<string>(Error.Problem(
                "Assistant.CatalogPayloadInvalid",
                "پاسخ کاتالوگ خوانده نشد."));
        }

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

        return JsonSerializer.Serialize(new
        {
            items = confirmed.Hits
                .Where(hit => string.IsNullOrWhiteSpace(hit.SkipReason) && hit.Price is not null)
                .Where(hit => !promotionOnly || hit.DiscountConfirmed)
                .Select(hit => new
                {
                    productId = hit.ProductId,
                    discountConfirmed = hit.DiscountConfirmed
                })
        }, AssistantJson.Web);
    }

    private async Task<Result<string>> CreditTerms(AssistantToolScope scope, CancellationToken cancellationToken)
    {
        Result<FinanceCreditSnapshot> account = await finance.GetCreditAccountAsync(
            scope.CustomerId,
            scope.UserId,
            cancellationToken);
        if (account.IsFailure)
        {
            return Result.Failure<string>(account.Error);
        }

        return JsonSerializer.Serialize(new
        {
            success = true,
            status = "ok",
            availableMinorUnits = account.Value.AvailableMinorUnits,
            limitMinorUnits = account.Value.LimitMinorUnits,
            committedMinorUnits = account.Value.CommittedMinorUnits,
            reservedMinorUnits = account.Value.ReservedMinorUnits,
            currencyConfirmed = false,
            settlementDueDate = (string?)null
        }, AssistantJson.Web);
    }
}
