using System.Reflection;
using System.Text.Json;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Assistant.Application.Abstractions.Data;
using OrderPro.Modules.Assistant.Application.Abstractions.Http;
using OrderPro.Modules.Assistant.Application.Abstractions.Safety;
using OrderPro.Modules.Assistant.Application.Abstractions.Tools;
using OrderPro.Modules.Assistant.Application.Assistant;
using OrderPro.Modules.Assistant.Application.Ordering;
using OrderPro.Modules.Assistant.Application.Tools;
using OrderPro.Modules.Assistant.Domain;
using OrderPro.Modules.Assistant.Domain.CheckoutPreviews;
using OrderPro.Modules.Assistant.Domain.Conversations;
using OrderPro.Modules.Assistant.UnitTests.Fakes;
using OrderPro.Modules.Catalog.PublicApi;
using OrderPro.Modules.Customers.PublicApi;
using OrderPro.Modules.Engagement.PublicApi;
using OrderPro.Modules.Finance.PublicApi;
using OrderPro.Modules.Ordering.PublicApi;
using OrderPro.Modules.Pricing.PublicApi;
using MediatR;

namespace OrderPro.Modules.Assistant.UnitTests.Assistant;

public sealed class AssistantPhase6AcceptanceTests
{
    private static readonly Guid ProductId = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");
    private static readonly Guid CartId = Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb");
    private static readonly Guid CustomerId = Guid.Parse("11111111-1111-1111-1111-111111111111");
    private static readonly Guid StoreId = Guid.Parse("22222222-2222-2222-2222-222222222222");
    private static readonly Guid OfferId = Guid.Parse("cccccccc-cccc-cccc-cccc-cccccccccccc");
    private static readonly Guid VisitId = Guid.Parse("dddddddd-dddd-dddd-dddd-dddddddddddd");
    private static readonly Guid OrderId = Guid.Parse("eeeeeeee-eeee-eeee-eeee-eeeeeeeeeeee");

    public static TheoryData<string> AllTools =>
    [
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
    ];

    [Theory]
    [MemberData(nameof(AllTools))]
    public async Task Unauthorized_tool_does_not_call_a_dependency(string tool)
    {
        var http = new ScriptedGateway(fail: true);
        var ordering = new FakeOrderingCartApi(Result.Failure<string>(Error.Problem("Ordering.Down", "down")));
        AssistantToolRegistry registry = CreateRegistry(http, ordering, failFinance: true);
        var scope = new AssistantToolScope(
            Guid.NewGuid(),
            CustomerId,
            StoreId,
            Guid.NewGuid(),
            "token",
            Permissions: new HashSet<string>(StringComparer.Ordinal),
            UserMessage: Intent(tool));

        Result<AssistantToolResult> result = await registry.ExecuteAsync(
            tool,
            Arguments(tool),
            scope,
            TestContext.Current.CancellationToken);

        Assert.True(result.IsFailure);
        Assert.Equal("Assistant.ToolDenied", result.Error.Code);
        Assert.Equal(0, http.Calls);
        Assert.Equal(0, ordering.GetCartCalls);
        Assert.Equal(0, ordering.AddCalls);
    }

    [Theory]
    [MemberData(nameof(AllTools))]
    public async Task Malformed_arguments_are_not_a_success(string tool)
    {
        var http = new ScriptedGateway(fail: false);
        AssistantToolRegistry registry = CreateRegistry(http, new FakeOrderingCartApi(CartJson()), failFinance: false);
        Result<AssistantToolResult> result = await registry.ExecuteAsync(
            tool,
            "not-json",
            AllowedScope(tool),
            TestContext.Current.CancellationToken);

        Assert.True(result.IsFailure);
        Assert.Equal("Assistant.Invalid", result.Error.Code);
        Assert.Equal(0, http.Calls);
    }

    [Theory]
    [MemberData(nameof(AllTools))]
    public async Task Dependency_failure_is_not_reported_as_success(string tool)
    {
        var http = new ScriptedGateway(fail: true);
        IOrderingCartApi ordering = new FailingOrdering();
        var history = new FakeOrderingPurchaseHistoryApi(
            Result.Failure<IReadOnlyList<OrderingTypicalBasketLine>>(Error.Problem("Ordering.Down", "down")),
            Result.Failure<OrderingNeighbourhoodBasket>(Error.Problem("Ordering.Down", "down")));
        AssistantToolRegistry registry = CreateRegistry(http, ordering, failFinance: true, history, new RecordingOutbound(fail: true));

        Result<AssistantToolResult> result = await registry.ExecuteAsync(
            tool,
            Arguments(tool),
            AllowedScope(tool),
            TestContext.Current.CancellationToken);

        if (result.IsSuccess)
        {
            Assert.False(result.Value.Success);
            Assert.DoesNotContain("\"success\":true", result.Value.ResultJson, StringComparison.Ordinal);
        }

        Assert.DoesNotContain("availableQuantity", result.IsSuccess ? result.Value.ResultJson : result.Error.Description, StringComparison.OrdinalIgnoreCase);
    }

    [Theory]
    [MemberData(nameof(AllTools))]
    public async Task Normal_scripted_call_does_not_leak_stock(string tool)
    {
        var http = new ScriptedGateway(fail: false);
        AssistantToolRegistry registry = CreateRegistry(http, new FakeOrderingCartApi(CartJson()), failFinance: false);
        Result<AssistantToolResult> result = await registry.ExecuteAsync(
            tool,
            Arguments(tool),
            AllowedScope(tool),
            TestContext.Current.CancellationToken);

        string text = result.IsSuccess ? result.Value.ResultJson : result.Error.Description;
        Assert.DoesNotContain("availableQuantity", text, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("\"available\":", text, StringComparison.OrdinalIgnoreCase);
        if (result.IsSuccess && result.Value.Success)
        {
            Assert.False(string.IsNullOrWhiteSpace(result.Value.ResultJson));
        }
    }

    [Fact]
    public void Opportunity_and_offer_ids_keep_only_the_product()
    {
        var opportunityId = Guid.Parse("99999999-9999-9999-9999-999999999999");
        string json = JsonSerializer.Serialize(new
        {
            items = new[] { new { id = opportunityId, productId = ProductId } }
        });
        Guid[] ids = [.. AssistantToolRegistry.ReadOpportunityProductIds(json)];
        Assert.Equal([ProductId], ids);

        string offers = JsonSerializer.Serialize(new
        {
            items = new[] { new { id = OfferId, product = new { id = ProductId, name = "oil" } } }
        });
        Assert.Equal([ProductId], [.. AssistantToolRegistry.ReadOfferProductIds(offers)]);
    }

    [Fact]
    public void Invalid_tool_text_is_not_a_successful_write()
    {
        Assert.False(AssistantToolRegistry.ReadSuccess("not-json"));
    }

    [Fact]
    public async Task Cart_read_keeps_the_root_id_for_the_next_tool()
    {
        AssistantToolRegistry registry = CreateRegistry(
            new ScriptedGateway(fail: false),
            new FakeOrderingCartApi(CartJson()),
            failFinance: false);
        Result<AssistantToolResult> cart = await registry.ExecuteAsync(
            "get_cart",
            "{}",
            AllowedScope("get_cart"),
            TestContext.Current.CancellationToken);

        Assert.True(cart.IsSuccess);
        string compact = ToolResultModelProjection.Compact("get_cart", "{}", cart.Value.ResultJson);
        Assert.Contains("cartId", compact, StringComparison.Ordinal);
        Assert.Contains(CartId.ToString(), compact, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Followup_without_an_order_does_not_send_an_order_notice()
    {
        var outbound = new RecordingOutbound();
        AssistantToolRegistry registry = CreateRegistry(
            new ScriptedGateway(fail: false),
            new FakeOrderingCartApi(CartJson()),
            failFinance: false,
            outbound: outbound);
        Result<AssistantToolResult> result = await registry.ExecuteAsync(
            "schedule_visit_followup",
            """{"template_key":"order_placed"}""",
            AllowedScope("schedule_visit_followup"),
            TestContext.Current.CancellationToken);

        Assert.True(result.IsFailure);
        Assert.Equal("Assistant.OrderNoticeRequiresOrder", result.Error.Code);
        Assert.Equal(0, outbound.OrderNotices);
        Assert.Equal(0, outbound.Followups);
    }

    private static AssistantToolScope AllowedScope(string tool)
    {
        var permissions = new HashSet<string>(AssistantToolAccess.Required(tool), StringComparer.Ordinal);
        return new AssistantToolScope(
            Guid.NewGuid(),
            CustomerId,
            StoreId,
            Guid.NewGuid(),
            "token",
            Permissions: permissions,
            UserMessage: Intent(tool));
    }

    private static string Intent(string tool) => tool switch
    {
        "add_to_cart" => "این کالا را اضافه کن",
        "remove_from_cart" => "این کالا را حذف کن",
        "reorder_to_cart" => "تکرار سفارش قبلی",
        "fill_cart_from_history" => "از سابقه سبد را پر کن",
        "fill_shelf_from_filters" => "قفسه را پر کن",
        "propose_customer_memory" => "این ترجیح را ثبت کن",
        "apply_personalized_offer" => "پیشنهاد را اعمال کن",
        "reject_personalized_offer" => "این پیشنهاد را رد کن",
        "complete_visit_mission" or "complete_scheduled_visit" => "ویزیت را ببند",
        "request_credit_offer" => "درخواست اعتبار 10 روز",
        "schedule_visit_followup" => "پیگیری ویزیت را اطلاع بده",
        "apply_visit_draft_to_cart" => "پیش نویس ویزیت را به سبد منتقل کن",
        "generate_personalized_offers" => "پیشنهاد شخصی بساز",
        "detect_sales_opportunities" => "فرصت فروش را ثبت کن",
        "preview_checkout" => "پیش فاکتور را نشان بده",
        _ => "وضعیت را بگو"
    };

    private static string Arguments(string tool) => tool switch
    {
        "search_products" or "browse_catalog" or "fill_shelf_from_filters" => """{"query":"رب"}""",
        "get_product_prices" or "check_availability" => $$"""{"product_ids":["{{ProductId}}"]}""",
        "add_to_cart" or "remove_from_cart" or "suggest_substitutes" or "list_incoming_stock" =>
            $$"""{"product_id":"{{ProductId}}","quantity":1}""",
        "get_order_items" or "get_order_status" or "reorder_to_cart" => $$"""{"order_number":"{{OrderId}}"}""",
        "get_neighbourhood_basket" => """{"scope":"nearby"}""",
        "propose_customer_memory" => """{"category":"PreferredBrand","value":"برند آزمایشی"}""",
        "apply_personalized_offer" or "reject_personalized_offer" => $$"""{"offer_id":"{{OfferId}}"}""",
        "complete_visit_mission" => $$"""{"mission_id":"{{VisitId}}","outcome":"no_order"}""",
        "request_credit_offer" => """{"terms_days":10}""",
        "schedule_visit_followup" => """{"template_key":"visit_completed"}""",
        "apply_visit_draft_to_cart" or "complete_scheduled_visit" => $$"""{"visit_id":"{{VisitId}}"}""",
        _ => "{}"
    };

    private static string CartJson() => JsonSerializer.Serialize(new
    {
        id = CartId,
        customerId = CustomerId,
        vendorBranches = Array.Empty<object>()
    });

    private static AssistantToolRegistry CreateRegistry(
        IAssistantHttpGateway http,
        IOrderingCartApi ordering,
        bool failFinance,
        FakeOrderingPurchaseHistoryApi? history = null,
        IAssistantOutbound? outbound = null) =>
        new(
            new AcceptanceCatalog(failFinance),
            new FakePricingApi(),
            new FakeEngagementApi(),
            new FakeCustomerApi(),
            ordering,
            new AssistantPurchaseHistoryCache(history ?? new FakeOrderingPurchaseHistoryApi()),
            new AcceptanceFinance(failFinance),
            http,
            new MemoryStore(),
            new NoopUnitOfWork(failFinance),
            Unused<ISender>(),
            outbound ?? new RecordingOutbound());


    private static T Unused<T>() where T : class => DispatchProxy.Create<T, UnusedProxy>();

    private sealed class FailingOrdering : IOrderingCartApi
    {
        private static Result<string> Down() => Result.Failure<string>(Error.Problem("Ordering.Down", "down"));

        public Task<Result<string>> ListCartsAsync(Guid actorUserId, Guid storeId, string bearerToken, CancellationToken cancellationToken = default) =>
            Task.FromResult(Down());

        public Task<Result<string>> AddProductsAsync(Guid actorUserId, Guid customerId, Guid storeId, IReadOnlyList<OrderingCartProductLine> lines, string idempotencyKey, string bearerToken, bool allowPartialStockFailures = false, Guid pricingUserId = default, bool isVisitorSession = false, CancellationToken cancellationToken = default) =>
            Task.FromResult(Down());

        public Task<Result<string>> RemoveCartItemAsync(Guid actorUserId, Guid cartId, Guid itemId, string idempotencyKey, string bearerToken, CancellationToken cancellationToken = default) =>
            Task.FromResult(Down());

        public Task<Result<string>> GetRecentOrdersAsync(Guid actorUserId, Guid customerId, Guid storeId, int limit, string bearerToken, string? search = null, CancellationToken cancellationToken = default) =>
            Task.FromResult(Down());

        public Task<Result<string>> PreviewCheckoutAsync(Guid actorUserId, Guid cartId, string bearerToken, string bodyJson, Guid pricingUserId = default, bool isVisitorSession = false, CancellationToken cancellationToken = default) =>
            Task.FromResult(Down());

        public Task<Result<string>> ConfirmCheckoutAsync(Guid actorUserId, Guid orderUserId, Guid cartId, string bearerToken, string bodyJson, Guid? visitId = null, Guid pricingUserId = default, bool isVisitorSession = false, CancellationToken cancellationToken = default) =>
            Task.FromResult(Down());

        public Task<Result<string>> GetOrderAsync(Guid actorUserId, Guid orderId, Guid customerId, Guid storeId, string bearerToken, CancellationToken cancellationToken = default) =>
            Task.FromResult(Down());

        public Task<Result<string>> ReorderAsync(Guid actorUserId, Guid orderId, Guid storeId, string idempotencyKey, string bearerToken, Guid pricingUserId = default, bool isVisitorSession = false, CancellationToken cancellationToken = default) =>
            Task.FromResult(Down());

        public Task<Result<string>> GetCartDiscountSuggestionsAsync(Guid actorUserId, Guid cartId, string bearerToken, Guid pricingUserId = default, bool isVisitorSession = false, Guid? vendorBranchId = null, CancellationToken cancellationToken = default) =>
            Task.FromResult(Down());
    }

    private sealed class AcceptanceFinance(bool fail) : IFinanceApi
    {
        public Task<Result<FinanceWalletSnapshot>> GetWalletAsync(Guid customerId, Guid userId, CancellationToken cancellationToken = default) =>
            fail
                ? Task.FromResult(Result.Failure<FinanceWalletSnapshot>(Error.Problem("Finance.Down", "down")))
                : Task.FromResult(Result.Success(new FinanceWalletSnapshot(Guid.NewGuid(), customerId, 59, true)));

        public Task<Result<FinanceCreditSnapshot>> GetCreditAccountAsync(Guid customerId, Guid userId, CancellationToken cancellationToken = default) =>
            fail
                ? Task.FromResult(Result.Failure<FinanceCreditSnapshot>(Error.Problem("Finance.Down", "down")))
                : Task.FromResult(Result.Success(new FinanceCreditSnapshot(Guid.NewGuid(), customerId, 900, 100, 0, 800)));
    }

    private sealed class AcceptanceCatalog(bool fail) : ICatalogQueryApi, ICatalogImportApi
    {
        public Task<IReadOnlyList<Guid>> SearchProductIdsAsync(string searchTerm, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<Guid>>([ProductId]);

        public Task<IReadOnlyList<CatalogProductLookupItem>> LookupProductsAsync(
            IReadOnlyCollection<Guid> productIds,
            CancellationToken cancellationToken = default) =>
            fail
                ? Task.FromResult<IReadOnlyList<CatalogProductLookupItem>>([])
                : Task.FromResult<IReadOnlyList<CatalogProductLookupItem>>(
                    [.. productIds.Select(id => new CatalogProductLookupItem(id, "رب", "sku", 1, 99, 1, 1000m, PiecesPerCarton: 12))]);

        public Task<Result<IReadOnlyList<CatalogProductDiscountFacts>>> GetProductDiscountFactsManyAsync(
            IReadOnlyList<Guid> productIds,
            Guid customerId,
            Guid storeId,
            Guid userId,
            CancellationToken cancellationToken = default) =>
            fail
                ? Task.FromResult(Result.Failure<IReadOnlyList<CatalogProductDiscountFacts>>(Error.Problem("Catalog.Down", "down")))
                : Task.FromResult(Result.Success<IReadOnlyList<CatalogProductDiscountFacts>>(
                    [.. productIds.Select(id => new CatalogProductDiscountFacts(id, "رب", "sku", "عدد", 1, 99, 1, 12, 0m, [], null, null))]));

        public Task<Result<CatalogProductDiscountFacts>> GetProductDiscountFactsAsync(
            Guid productId,
            Guid customerId,
            Guid storeId,
            Guid userId,
            CancellationToken cancellationToken = default) =>
            fail
                ? Task.FromResult(Result.Failure<CatalogProductDiscountFacts>(Error.Problem("Catalog.Down", "down")))
                : Task.FromResult(Result.Success(new CatalogProductDiscountFacts(productId, "رب", "sku", "عدد", 1, 99, 1, 12, 0m, [], null, null)));

        public Task<ImportCatalogProductsResponse> ImportProductsAsync(ImportCatalogProductsRequest request, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<ImportCatalogBrandsResponse> ImportBrandsAsync(ImportCatalogBrandsRequest request, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<ImportCatalogCategoriesResponse> ImportCategoriesAsync(ImportCatalogCategoriesRequest request, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<ImportCatalogProductCategoriesResponse> ImportProductCategoriesAsync(ImportCatalogProductCategoriesRequest request, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();
    }

    private sealed class ScriptedGateway(bool fail) : IAssistantHttpGateway
    {
        public int Calls { get; private set; }

        public Task<Result<string>> SendAsync(
            string clientName,
            string method,
            string path,
            string bearer,
            string? jsonBody,
            CancellationToken cancellationToken)
        {
            Calls++;
            cancellationToken.ThrowIfCancellationRequested();
            if (fail)
            {
                return Task.FromResult(Result.Failure<string>(Error.Problem("Assistant.DependencyUnavailable", "down")));
            }

            if (path.Contains("availability", StringComparison.OrdinalIgnoreCase))
            {
                return Task.FromResult(Result.Success(
                    $$"""{"items":[{"productId":"{{ProductId}}","available":100}]}"""));
            }

            if (path.Contains("catalog/products", StringComparison.OrdinalIgnoreCase))
            {
                return Task.FromResult(Result.Success(
                    $$"""{"items":[{"id":"{{ProductId}}","name":"رب","basePrice":1000}]}"""));
            }

            if (path.Contains("policies", StringComparison.OrdinalIgnoreCase))
            {
                return Task.FromResult(Result.Success("""[{"id":"aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa","name":"policy","isActive":true,"ruleJson":"{\"maxProposedCreditTermDays\":30}"}]"""));
            }

            if (path.Contains("credit-accounts", StringComparison.OrdinalIgnoreCase))
            {
                return Task.FromResult(Result.Success("""{"availableMinorUnits":800,"limitMinorUnits":900,"committedMinorUnits":100,"reservedMinorUnits":0}"""));
            }

            if (path.Contains("weekly-plans", StringComparison.OrdinalIgnoreCase))
            {
                return Task.FromResult(Result.Success("""{"visits":[]}"""));
            }

            if (string.Equals(method, "POST", StringComparison.OrdinalIgnoreCase)
                && (path.Contains("/reject", StringComparison.OrdinalIgnoreCase)
                    || path.Contains("/apply", StringComparison.OrdinalIgnoreCase)
                    || path.Contains("/complete", StringComparison.OrdinalIgnoreCase)))
            {
                return Task.FromResult(Result.Success(string.Empty));
            }

            return Task.FromResult(Result.Success("""{"items":[],"visits":[],"success":true}"""));
        }
    }

    private sealed class MemoryStore : IAssistantRepository
    {
        public void AddMemory(CustomerMemory memory)
        {
        }

        public Task<IReadOnlyList<CustomerMemory>> ListCustomerMemoriesAsync(Guid customerId, Guid storeId, DateTime now, CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<CustomerMemory>>([]);

        public void AddConversation(Conversation conversation) => throw new NotSupportedException();
        public Task<Conversation?> GetConversationAsync(Guid id, CancellationToken cancellationToken) => throw new NotSupportedException();
        public Task<IReadOnlyList<Conversation>> ListConversationsByIdsAsync(IReadOnlyCollection<Guid> ids, CancellationToken cancellationToken) => throw new NotSupportedException();
        public Task<Conversation?> GetOpenConversationAsync(Guid userId, Guid customerId, Guid storeId, CancellationToken cancellationToken) => throw new NotSupportedException();
        public void AddMessage(ConversationMessage message) => throw new NotSupportedException();
        public void AddTurn(AgentTurn turn) => throw new NotSupportedException();
        public Task<AgentTurn?> GetTurnAsync(Guid id, CancellationToken cancellationToken) => throw new NotSupportedException();
        public Task<AgentTurn?> GetTurnByRequestIdAsync(Guid conversationId, string requestId, CancellationToken cancellationToken) => throw new NotSupportedException();
        public Task<CustomerMemory?> GetMemoryAsync(Guid id, CancellationToken cancellationToken) => throw new NotSupportedException();
        public Task<IReadOnlyList<CustomerMemory>> ListActiveMemoriesAsync(Guid customerId, Guid storeId, DateTime now, int limit, CancellationToken cancellationToken) => throw new NotSupportedException();
        public void RemoveMemory(CustomerMemory memory) => throw new NotSupportedException();
        public Task<AgentTurn?> GetProcessingTurnAsync(Guid conversationId, CancellationToken cancellationToken) => throw new NotSupportedException();
        public void AddCheckoutPreview(CheckoutPreview preview) => throw new NotSupportedException();
        public Task<CheckoutPreview?> GetCheckoutPreviewByTokenAsync(string token, CancellationToken cancellationToken) => throw new NotSupportedException();
        public Task<(IReadOnlyList<Conversation> Items, int Total)> SearchConversationsAsync(int page, int pageSize, Guid? userId, Guid? customerId, Guid? storeId, ConversationStatus? status, string? searchTerm, IReadOnlyCollection<Guid> matchedCustomerIds, IReadOnlyCollection<Guid> matchedUserIds, IReadOnlyCollection<Guid> matchedStoreIds, CancellationToken cancellationToken) => throw new NotSupportedException();
        public Task<(IReadOnlyList<CustomerMemory> Items, int Total)> SearchMemoriesAsync(int page, int pageSize, Guid? customerId, Guid? storeId, MemoryStatus? status, string? searchTerm, IReadOnlyCollection<Guid> matchedCustomerIds, IReadOnlyCollection<Guid> matchedStoreIds, IReadOnlyCollection<Guid> matchedUserIds, CancellationToken cancellationToken) => throw new NotSupportedException();
        public Task<(IReadOnlyList<AgentTurn> Items, int Total)> SearchTurnsAsync(int page, int pageSize, Guid? conversationId, TurnStatus? status, string? searchTerm, CancellationToken cancellationToken) => throw new NotSupportedException();
        public Task<(IReadOnlyList<ConversationMessage> Items, int Total)> SearchMessagesAsync(int page, int pageSize, Guid? conversationId, MessageRole? role, string? toolName, string? searchTerm, CancellationToken cancellationToken) => throw new NotSupportedException();
        public Task<IReadOnlyList<ConversationMessage>> ListMessagesForConversationAsync(Guid conversationId, int limit, CancellationToken cancellationToken) => throw new NotSupportedException();
        public Task<IReadOnlyList<AgentTurn>> ListTurnsForConversationAsync(Guid conversationId, CancellationToken cancellationToken) => throw new NotSupportedException();
        public Task<IReadOnlyList<AgentTurn>> ListOrphanedTurnsAsync(DateTime olderThanUtc, int limit, CancellationToken cancellationToken) => throw new NotSupportedException();
        public Task<IReadOnlyList<Conversation>> ListStaleLeasedConversationsAsync(DateTime olderThanUtc, int limit, CancellationToken cancellationToken) => throw new NotSupportedException();
        public Task<int> PurgeClosedConversationsAsync(DateTime olderThanUtc, CancellationToken cancellationToken) => throw new NotSupportedException();
        public Task<int> PurgeRejectedMemoriesAsync(DateTime olderThanUtc, CancellationToken cancellationToken) => throw new NotSupportedException();
        public Task<int> PurgeToolMessagesAsync(DateTime olderThanUtc, CancellationToken cancellationToken) => throw new NotSupportedException();
    }

    private sealed class NoopUnitOfWork(bool fail = false) : IUnitOfWork
    {
        public Task<int> SaveChangesAsync(CancellationToken cancellationToken = default) =>
            fail
                ? Task.FromException<int>(new InvalidOperationException("store down"))
                : Task.FromResult(1);
    }

    private sealed class RecordingOutbound(bool fail = false) : IAssistantOutbound
    {
        public int OrderNotices { get; private set; }
        public int Followups { get; private set; }

        public Task<Result> NotifyOrderPlacedAsync(Guid userId, string ordersText, string bearer, CancellationToken cancellationToken)
        {
            OrderNotices++;
            return Task.FromResult(fail ? Result.Failure(Error.Problem("Assistant.DependencyUnavailable", "down")) : Result.Success());
        }

        public Task<Result> NotifyVisitFollowupAsync(Guid userId, string templateKey, string bearer, CancellationToken cancellationToken)
        {
            Followups++;
            return Task.FromResult(fail ? Result.Failure(Error.Problem("Assistant.DependencyUnavailable", "down")) : Result.Success());
        }
    }

#pragma warning disable CA1515
    public class UnusedProxy : DispatchProxy
#pragma warning restore CA1515
    {
        protected override object? Invoke(MethodInfo? targetMethod, object?[]? args) =>
            throw new InvalidOperationException(targetMethod?.Name);
    }
}
