using System.Net;
using System.Reflection;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Logging.Abstractions;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Assistant.Application.Abstractions.Catalog;
using OrderPro.Modules.Assistant.Application.Abstractions.Data;
using OrderPro.Modules.Assistant.Application.Abstractions.Http;
using OrderPro.Modules.Assistant.Application.Abstractions.Safety;
using OrderPro.Modules.Assistant.Application.Abstractions.Tools;
using OrderPro.Modules.Assistant.Application.Assistant;
using OrderPro.Modules.Assistant.Application.Finance;
using OrderPro.Modules.Assistant.Application.Ordering;
using OrderPro.Modules.Assistant.Application.Tools;
using OrderPro.Modules.Assistant.Domain;
using OrderPro.Modules.Assistant.Domain.CheckoutPreviews;
using OrderPro.Modules.Assistant.Domain.Conversations;
using OrderPro.Modules.Assistant.Infrastructure.Http;
using OrderPro.Modules.Assistant.UnitTests.Fakes;
using OrderPro.Modules.Catalog.PublicApi;
using OrderPro.Modules.Customers.PublicApi;
using OrderPro.Modules.Engagement.PublicApi;
using OrderPro.Modules.Finance.PublicApi;
using OrderPro.Modules.Ordering.PublicApi;
using OrderPro.Modules.Pricing.PublicApi;
using MediatR;

namespace OrderPro.Modules.Assistant.UnitTests.Assistant;

public sealed class AssistantPhase5AccessTests
{
    [Theory]
    [InlineData(400, "Assistant.Invalid")]
    [InlineData(401, "Assistant.Unauthorized")]
    [InlineData(403, "Assistant.ToolDenied")]
    [InlineData(404, "Assistant.NotFound")]
    [InlineData(409, "Assistant.Conflict")]
    [InlineData(422, "Assistant.Invalid")]
    [InlineData(429, "Assistant.RateLimited")]
    [InlineData(500, "Assistant.DependencyUnavailable")]
    public void Http_statuses_stay_distinct(int status, string code)
    {
        Assert.Equal(code, AssistantHttpStatus.Map("Assistant.Finance", status).Code);
        Assert.DoesNotContain("token", AssistantHttpStatus.Map("Assistant.Finance", status).Description, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Writes_are_not_retried()
    {
        Assert.False(AssistantHttpStatus.CanRetry("POST", 500));
        Assert.True(AssistantHttpStatus.CanRetry("GET", 503));
        Assert.False(AssistantHttpStatus.CanRetry("GET", 400));
    }

    [Fact]
    public void Retry_after_beyond_the_budget_is_not_shortened_into_an_early_retry()
    {
        var retryAfter = new System.Net.Http.Headers.RetryConditionHeaderValue(TimeSpan.FromSeconds(30));
        Assert.False(AssistantHttpStatus.RetryAfterFits(retryAfter, TimeSpan.FromSeconds(4), DateTimeOffset.UtcNow));
        Assert.True(AssistantHttpStatus.RetryAfterFits(
            new System.Net.Http.Headers.RetryConditionHeaderValue(TimeSpan.FromSeconds(1)),
            TimeSpan.FromSeconds(4),
            DateTimeOffset.UtcNow));
    }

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
    public void Each_tool_requires_its_destination_permission(string tool)
    {
        string[] required = AssistantToolAccess.Required(tool);
        Assert.NotEmpty(required);
        var granted = new HashSet<string>(required, StringComparer.Ordinal);
        Assert.True(AssistantToolAccess.Allows(tool, granted));
        granted.Remove(required[^1]);
        Assert.False(AssistantToolAccess.Allows(tool, granted));
    }

    [Fact]
    public void Customer_without_visitor_permission_does_not_see_visit_tools()
    {
        var permissions = new HashSet<string>(StringComparer.Ordinal)
        {
            AssistantToolAccess.CustomerAssistantWrite,
            AssistantToolAccess.CustomerCatalogRead
        };
        Assert.False(AssistantToolAccess.Allows("get_visit_plan", permissions));
        Assert.False(AssistantToolAccess.Allows("get_daily_briefing", permissions));
        Assert.True(AssistantToolAccess.Allows("search_products", permissions));
        Assert.Contains(AssistantToolAccess.VisitorAppAccess, AssistantToolAccess.Required("get_visit_plan"));
        Assert.Contains(AssistantToolAccess.WriteVisits, AssistantToolAccess.Required("complete_scheduled_visit"));
        Assert.Contains(AssistantToolAccess.CustomerFinanceRead, AssistantToolAccess.Required("get_wallet_and_credit"));
    }

    [Fact]
    public void Ambiguous_credit_request_needs_a_clear_customer_ask()
    {
        Assert.False(AssistantToolConsent.Allows("request_credit_offer", "سلام", [], false));
        Assert.True(AssistantToolConsent.Allows("request_credit_offer", "درخواست اعتبار 10 روز", [], false));
        Assert.False(AssistantToolConsent.Allows("preview_checkout", "سفارش را نهایی کن", [], false));
        Assert.True(AssistantToolConsent.Allows("add_to_cart", "همین را اضافه کن", [], false));
    }

    [Fact]
    public void Local_business_day_changes_at_tehran_midnight()
    {
        DateOnly before = AssistantToolRegistry.LocalBusinessDay(new DateTime(2026, 12, 27, 20, 20, 0, DateTimeKind.Utc));
        DateOnly after = AssistantToolRegistry.LocalBusinessDay(new DateTime(2026, 12, 27, 20, 40, 0, DateTimeKind.Utc));
        Assert.Equal(new DateOnly(2026, 12, 27), before);
        Assert.Equal(new DateOnly(2026, 12, 28), after);
    }

    [Fact]
    public async Task One_finance_source_down_does_not_invent_a_zero_balance()
    {
        var finance = new PartialFinance();
        Result<string> result = await AssistantFinanceQueries.GetWalletAndCreditAsync(
            finance,
            Guid.NewGuid(),
            Guid.NewGuid(),
            TestContext.Current.CancellationToken);
        using var document = JsonDocument.Parse(result.Value);
        Assert.Equal("partial", document.RootElement.GetProperty("status").GetString());
        Assert.Equal(59, document.RootElement.GetProperty("wallet").GetProperty("balanceMinorUnits").GetInt64());
        Assert.Equal("unavailable", document.RootElement.GetProperty("credit").GetProperty("status").GetString());
        Assert.False(document.RootElement.GetProperty("credit").TryGetProperty("availableMinorUnits", out _));
        Assert.False(document.RootElement.GetProperty("currencyConfirmed").GetBoolean());

        string compact = ToolResultModelProjection.Compact("get_wallet_and_credit", "{}", result.Value);
        Assert.Contains("59", compact, StringComparison.Ordinal);
        Assert.Contains("unavailable", compact, StringComparison.Ordinal);
        Assert.DoesNotContain("\"availableMinorUnits\":0", compact, StringComparison.Ordinal);

        FinanceRead read = FinanceReadReply.Compose(result.Value);
        Assert.Contains("59", read.Text, StringComparison.Ordinal);
        Assert.Contains("در دسترس نیست", read.Text, StringComparison.Ordinal);
        Assert.DoesNotContain("ریال", read.Text, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Denied_visit_plan_does_not_call_the_service()
    {
        var http = new ScriptedHttp();
        AssistantToolRegistry registry = CreateRegistry(http, new MemoryStore());
        var scope = new AssistantToolScope(
            Guid.NewGuid(),
            Guid.NewGuid(),
            Guid.NewGuid(),
            Guid.NewGuid(),
            "token",
            Permissions: new HashSet<string>(StringComparer.Ordinal) { AssistantToolAccess.CustomerAssistantWrite });

        Result<AssistantToolResult> result = await registry.ExecuteAsync(
            "get_visit_plan",
            "{}",
            scope,
            TestContext.Current.CancellationToken);

        Assert.True(result.IsFailure);
        Assert.Equal("Assistant.ToolDenied", result.Error.Code);
        Assert.Equal(0, http.Calls);
    }

    [Fact]
    public async Task Credit_request_without_clear_intent_has_no_side_effect()
    {
        var http = new ScriptedHttp();
        AssistantToolRegistry registry = CreateRegistry(http, new MemoryStore());
        var scope = new AssistantToolScope(
            Guid.NewGuid(),
            Guid.NewGuid(),
            Guid.NewGuid(),
            Guid.NewGuid(),
            "token",
            Permissions: new HashSet<string>(AssistantToolAccess.Required("request_credit_offer"), StringComparer.Ordinal),
            UserMessage: "سلام");

        Result<AssistantToolResult> result = await registry.ExecuteAsync(
            "request_credit_offer",
            """{"terms_days":10}""",
            scope,
            TestContext.Current.CancellationToken);

        Assert.True(result.IsSuccess);
        Assert.False(result.Value.Success);
        Assert.Contains("needs_confirmation", result.Value.ResultJson, StringComparison.Ordinal);
        Assert.Equal(0, http.Calls);
    }

    [Fact]
    public async Task Memory_rejects_undefined_category_and_sensitive_text_without_writing()
    {
        var memories = new MemoryStore();
        AssistantToolRegistry registry = CreateRegistry(new ScriptedHttp(), memories);
        AssistantToolScope scope = Scope();

        Result<AssistantToolResult> badCategory = await registry.ExecuteAsync(
            "propose_customer_memory",
            """{"category":"999","value":"برند روغن"}""",
            scope,
            TestContext.Current.CancellationToken);
        Result<AssistantToolResult> empty = await registry.ExecuteAsync(
            "propose_customer_memory",
            """{"category":"PreferredBrand","value":" "}""",
            scope,
            TestContext.Current.CancellationToken);
        Result<AssistantToolResult> secret = await registry.ExecuteAsync(
            "propose_customer_memory",
            """{"category":"PreferredBrand","value":"password 123"}""",
            scope,
            TestContext.Current.CancellationToken);

        Assert.True(badCategory.IsFailure);
        Assert.Equal("Assistant.InvalidMemoryCategory", badCategory.Error.Code);
        Assert.True(empty.IsFailure);
        Assert.True(secret.IsFailure);
        Assert.Equal(0, memories.Writes);
    }

    [Fact]
    public async Task Visit_plan_keeps_only_the_local_day_in_route_order()
    {
        DateOnly today = AssistantToolRegistry.LocalBusinessDay(DateTime.UtcNow);
        string other = today.AddDays(-1).ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture);
        string current = today.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture);
        var http = new ScriptedHttp();
        http.OnGet("v1/fieldsales/weekly-plans", JsonSerializer.Serialize(new
        {
            visits = new object[]
            {
                new { id = Guid.NewGuid(), visitDate = other, storeName = "دیروز", sequence = 1, status = "pending", customerId = Guid.NewGuid() },
                new { id = Guid.NewGuid(), visitDate = current, storeName = "دوم", sequence = 2, status = "pending" },
                new { id = Guid.NewGuid(), visitDate = current, storeName = "اول", sequence = 1, status = "pending" }
            }
        }));
        AssistantToolRegistry registry = CreateRegistry(http, new MemoryStore());
        Result<AssistantToolResult> result = await registry.ExecuteAsync(
            "get_visit_plan",
            "{}",
            Scope(AssistantToolAccess.VisitorAppAccess),
            TestContext.Current.CancellationToken);

        Assert.True(result.IsSuccess, result.IsFailure ? result.Error.Description : null);
        using var plan = JsonDocument.Parse(result.Value.ResultJson);
        string[] stores = [.. plan.RootElement.GetProperty("visits").EnumerateArray().Select(item => item.GetProperty("storeName").GetString() ?? string.Empty)];
        Assert.Equal(["اول", "دوم"], stores);
        Assert.DoesNotContain("customerId", result.Value.ResultJson, StringComparison.OrdinalIgnoreCase);
        string compact = ToolResultModelProjection.Compact("get_visit_plan", "{}", result.Value.ResultJson);
        Assert.Contains("storeName", compact, StringComparison.Ordinal);
        Assert.Contains("visitDate", compact, StringComparison.Ordinal);
        Assert.Contains("sequence", compact, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Ambiguous_visit_outcome_is_not_saved_as_no_order()
    {
        var http = new ScriptedHttp();
        AssistantToolRegistry registry = CreateRegistry(http, new MemoryStore());
        Result<AssistantToolResult> result = await registry.ExecuteAsync(
            "complete_visit_mission",
            $$"""{"mission_id":"{{Guid.NewGuid()}}","outcome":"completed"}""",
            Scope(AssistantToolAccess.VisitorAppAccess, "ویزیت را ببند"),
            TestContext.Current.CancellationToken);

        Assert.True(result.IsFailure);
        Assert.Equal("Assistant.VisitOutcomeRequired", result.Error.Code);
        Assert.Equal(0, http.Calls);
    }

    [Fact]
    public async Task Followup_without_an_order_does_not_send_an_order_notice()
    {
        var outbound = new RecordingOutbound();
        AssistantToolRegistry registry = CreateRegistry(new ScriptedHttp(), new MemoryStore(), outbound);
        Result<AssistantToolResult> result = await registry.ExecuteAsync(
            "schedule_visit_followup",
            """{"template_key":"visit_completed"}""",
            Scope(message: "پیگیری را بفرست"),
            TestContext.Current.CancellationToken);

        Assert.True(result.IsSuccess, result.IsFailure ? result.Error.Description : null);
        Assert.Contains("current_user", result.Value.ResultJson, StringComparison.Ordinal);
        Assert.Contains("\"sentToOtherCustomer\":false", result.Value.ResultJson, StringComparison.Ordinal);
        Assert.Equal(0, outbound.OrderNotices);
        Assert.Equal(1, outbound.Followups);
    }

    [Fact]
    public async Task Gateway_separates_empty_success_invalid_body_and_write_retry()
    {
        using var handler = new QueueHandler();
        handler.Enqueue(HttpStatusCode.NoContent, string.Empty);
        handler.Enqueue(HttpStatusCode.OK, "not-json");
        handler.Enqueue(HttpStatusCode.InternalServerError, "fail");
        var gateway = new HttpAssistantGateway(new FixedFactory(handler), NullLogger<HttpAssistantGateway>.Instance);

        Result<string> empty = await gateway.SendAsync("Assistant.Engagement", "POST", "v1/engagement/fixture/reject", "token", "{}", TestContext.Current.CancellationToken);
        Result<string> invalid = await gateway.SendAsync("Assistant.Engagement", "GET", "v1/engagement/fixture", "token", null, TestContext.Current.CancellationToken);
        Result<string> write = await gateway.SendAsync("Assistant.Engagement", "POST", "v1/engagement/fixture", "token", "{}", TestContext.Current.CancellationToken);

        Assert.True(empty.IsSuccess);
        Assert.Equal(string.Empty, empty.Value);
        Assert.True(invalid.IsFailure);
        Assert.Equal("Assistant.InvalidBody", invalid.Error.Code);
        Assert.True(write.IsFailure);
        Assert.Equal(3, handler.Calls);
    }

    [Fact]
    public async Task Cancelled_gateway_call_does_not_become_a_success()
    {
        using var handler = new QueueHandler();
        var gateway = new HttpAssistantGateway(new FixedFactory(handler), NullLogger<HttpAssistantGateway>.Instance);
        using var cancelled = new CancellationTokenSource();
        await cancelled.CancelAsync();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => gateway.SendAsync(
            "Assistant.Finance",
            "GET",
            "v1/finance/credit-accounts/x",
            "token",
            null,
            cancelled.Token));
    }

    private static AssistantToolScope Scope(string? permission = null, string? message = null)
    {
        var permissions = new HashSet<string>(StringComparer.Ordinal) { AssistantToolAccess.CustomerAssistantWrite };
        if (permission is not null)
        {
            permissions.Add(permission);
        }

        permissions.Add(AssistantToolAccess.WriteVisits);
        return new AssistantToolScope(
            Guid.NewGuid(),
            Guid.NewGuid(),
            Guid.NewGuid(),
            Guid.NewGuid(),
            "token",
            Permissions: permissions,
            UserMessage: message);
    }

    private static AssistantToolRegistry CreateRegistry(IAssistantHttpGateway http, IAssistantRepository store, IAssistantOutbound? outbound = null) =>
        new(
            Unused<ICatalogQueryApi>(),
            Unused<IPricingQueryApi>(),
            Unused<IEngagementPricingApi>(),
            Unused<ICustomerStoreAccessApi>(),
            new FakeOrderingCartApi(),
            new AssistantPurchaseHistoryCache(new FakeOrderingPurchaseHistoryApi()),
            Unused<IFinanceApi>(),
            http,
            store,
            new NoopUnitOfWork(),
            Unused<ISender>(),
            outbound ?? new RecordingOutbound());

    private static T Unused<T>() where T : class => DispatchProxy.Create<T, UnusedProxy>();

    private sealed class PartialFinance : IFinanceApi
    {
        public Task<Result<FinanceWalletSnapshot>> GetWalletAsync(Guid customerId, Guid userId, CancellationToken cancellationToken = default) =>
            Task.FromResult(Result.Success(new FinanceWalletSnapshot(Guid.NewGuid(), customerId, 59, true)));

        public Task<Result<FinanceCreditSnapshot>> GetCreditAccountAsync(Guid customerId, Guid userId, CancellationToken cancellationToken = default) =>
            Task.FromResult(Result.Failure<FinanceCreditSnapshot>(Error.Problem("Finance.CreditUnavailable", "credit down")));
    }

    private sealed class ScriptedHttp : IAssistantHttpGateway
    {
        private readonly Dictionary<string, string> gets = new(StringComparer.Ordinal);

        public int Calls { get; private set; }

        public void OnGet(string path, string body) => gets[path] = body;

        public Task<Result<string>> SendAsync(string clientName, string method, string path, string bearer, string? jsonBody, CancellationToken cancellationToken)
        {
            Calls++;
            if (gets.TryGetValue(path, out string? body))
            {
                return Task.FromResult(Result.Success(body));
            }

            return Task.FromResult(Result.Failure<string>(AssistantErrors.NotFound));
        }
    }

    private sealed class MemoryStore : IAssistantRepository
    {
        public int Writes { get; private set; }

        public void AddMemory(CustomerMemory memory) => Writes++;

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

    private sealed class NoopUnitOfWork : IUnitOfWork
    {
        public Task<int> SaveChangesAsync(CancellationToken cancellationToken = default) => Task.FromResult(1);
    }

    private sealed class RecordingOutbound : IAssistantOutbound
    {
        public int OrderNotices { get; private set; }
        public int Followups { get; private set; }

        public Task<Result> NotifyOrderPlacedAsync(Guid userId, string ordersText, string bearer, CancellationToken cancellationToken)
        {
            OrderNotices++;
            return Task.FromResult(Result.Success());
        }

        public Task<Result> NotifyVisitFollowupAsync(Guid userId, string templateKey, string bearer, CancellationToken cancellationToken)
        {
            Followups++;
            return Task.FromResult(Result.Success());
        }
    }

    private sealed class QueueHandler : HttpMessageHandler
    {
        private readonly Queue<HttpResponseMessage> responses = new();
        public int Calls { get; private set; }

        public void Enqueue(HttpStatusCode status, string body)
        {
#pragma warning disable CA2000
            var response = new HttpResponseMessage(status)
            {
                Content = new StringContent(body, Encoding.UTF8, "application/json")
            };
#pragma warning restore CA2000
            responses.Enqueue(response);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                while (responses.Count > 0)
                {
                    responses.Dequeue().Dispose();
                }
            }

            base.Dispose(disposing);
        }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Calls++;
            cancellationToken.ThrowIfCancellationRequested();
            return Task.FromResult(responses.Count == 0 ? new HttpResponseMessage(HttpStatusCode.OK) : responses.Dequeue());
        }
    }

    private sealed class FixedFactory(HttpMessageHandler handler) : IHttpClientFactory
    {
        public HttpClient CreateClient(string name) => new(handler, disposeHandler: false)
        {
            BaseAddress = new Uri("https://assistant.test/")
        };
    }

#pragma warning disable CA1515
    public class UnusedProxy : DispatchProxy
#pragma warning restore CA1515
    {
        protected override object? Invoke(MethodInfo? targetMethod, object?[]? args) =>
            throw new InvalidOperationException(targetMethod?.Name);
    }
}
