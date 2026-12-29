using System.Collections.Concurrent;
using System.Text.Json;
using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Assistant.Application.Abstractions.Assistant;
using OrderPro.Modules.Assistant.Application.Abstractions.Data;
using OrderPro.Modules.Assistant.Application.Abstractions.Llm;
using OrderPro.Modules.Assistant.Application.Abstractions.Safety;
using OrderPro.Modules.Assistant.Application.Abstractions.Tools;
using OrderPro.Modules.Assistant.Application.Assistant;
using OrderPro.Modules.Assistant.Domain;
using OrderPro.Modules.Assistant.Domain.CheckoutPreviews;
using OrderPro.Modules.Assistant.Domain.Conversations;
using OrderPro.Modules.Customers.PublicApi;
using OrderPro.Modules.Identity.PublicApi;

namespace OrderPro.Modules.Assistant.UnitTests.Assistant;

/// <summary>
/// Phase-1 gate: real <see cref="AssistantTurnRunner"/> with a scripted model —
/// Persian request → purchasable suggestion with carton price → add → per-line reply.
/// </summary>
public sealed class AssistantTurnRunnerControlledModelTests
{
    private static HashSet<string> FullCustomerPermissions() =>
    [
        "customer-assistant:write",
        "customer-catalog:read",
        "customer-pricing:read",
        "customer-carts:write",
        "customer-orders:read",
        "customer-checkout:write",
        "customer-finance:read",
        "customer-promotions:read"
    ];

    private static readonly Guid OilId = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");
    private static readonly Guid UserId = Guid.Parse("99999999-9999-9999-9999-999999999999");
    private static readonly Guid CustomerId = Guid.Parse("11111111-1111-1111-1111-111111111111");
    private static readonly Guid StoreId = Guid.Parse("22222222-2222-2222-2222-222222222222");

    [Fact]
    public async Task Persian_suggest_then_add_carton_uses_runner_and_differentiated_cart_reply()
    {
        var store = new InMemoryAssistantRepository();
        var clock = new FixedClock(new DateTime(2026, 3, 13, 12, 0, 0, DateTimeKind.Utc));
        var tools = new ScriptedTools(OilId);
        var llm = new ScriptedLlm(OilId);
        var runner = new AssistantTurnRunner(
            store,
            new AllowAllCustomers(),
            new DefaultIdentity(),
            new NoopUnitOfWork(),
            clock,
            llm,
            tools,
            new AllowAllLimiter(),
            new PassthroughClaimGuard(),
            new NoopAnalytics(),
            new NoopOutbound(),
            new AssistantRuntimeOptions { MaxRounds = 6, MaxToolCalls = 8, LeaseSeconds = 120 });

        Result<AssistantTurnOutcome> suggest = await runner.RunAsync(
            new AssistantTurnRequest(
                UserId,
                Guid.Empty,
                CustomerId,
                StoreId,
                "token",
                "یک کارتن روغن مایع بده",
                "idem-suggest-turn-01",
                CreateConversationIfMissing: true,
                Permissions: FullCustomerPermissions()),
            TestContext.Current.CancellationToken);

        Assert.True(suggest.IsSuccess, suggest.IsFailure ? suggest.Error.Code + ": " + suggest.Error.Description : null);
        Assert.Equal("Completed", suggest.Value.Status);
        Assert.Contains("۲۰۰۰۰۰", suggest.Value.Reply, StringComparison.Ordinal);
        Assert.DoesNotContain("\"available\"", suggest.Value.Reply, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("search_products", tools.ExecutedNames);

        Result<AssistantTurnOutcome> add = await runner.RunAsync(
            new AssistantTurnRequest(
                UserId,
                suggest.Value.ConversationId,
                CustomerId,
                StoreId,
                "token",
                "همین‌ها را اضافه کن",
                "idem-add-cart-turn-01",
                CreateConversationIfMissing: false,
                Permissions: FullCustomerPermissions()),
            TestContext.Current.CancellationToken);

        Assert.True(add.IsSuccess, add.IsFailure ? add.Error.Code + ": " + add.Error.Description : null);
        Assert.Equal("Completed", add.Value.Status);
        Assert.Contains("افزوده", add.Value.Reply, StringComparison.Ordinal);
        Assert.Contains("12", add.Value.Reply, StringComparison.Ordinal);
        Assert.DoesNotContain("موجودی ۱۹", add.Value.Reply, StringComparison.Ordinal);
        Assert.Contains("add_to_cart", tools.ExecutedNames);
        Assert.True(llm.CompleteCalls >= 3);
    }

    private sealed class ScriptedLlm(Guid oilId) : IAssistantLlmClient
    {
        public bool IsConfigured => true;

        public LlmCallTrace LastTrace { get; private set; } =
            new(1, 1, 200);

        public int CompleteCalls { get; private set; }

        public Task<Result<LlmCompletion>> CompleteAsync(
            IReadOnlyList<LlmChatMessage> messages,
            IReadOnlyList<object> toolSchemas,
            TimeSpan timeout,
            CancellationToken cancellationToken)
        {
            CompleteCalls++;
            LastTrace = new LlmCallTrace(1, 5, 200, Model: "scripted");
            string lastUser = messages.LastOrDefault(item => item.Role == "user")?.Content ?? string.Empty;
            bool addIntent = lastUser.Contains("اضافه", StringComparison.Ordinal);
            bool hasSearchTool = messages.Any(item =>
                string.Equals(item.Role, "tool", StringComparison.OrdinalIgnoreCase)
                && string.Equals(item.Name, "search_products", StringComparison.OrdinalIgnoreCase));

            if (toolSchemas.Count == 0)
            {
                return Task.FromResult(Result.Success(new LlmCompletion("انجام شد.", [])));
            }

            if (!addIntent)
            {
                if (!hasSearchTool)
                {
                    return Task.FromResult(Result.Success(new LlmCompletion(
                        null,
                        [new LlmToolCall("c1", "search_products", """{"query":"روغن مایع","limit":4}""")])));
                }

                return Task.FromResult(Result.Success(new LlmCompletion(
                    "روغن مایع با قیمت کارتن ۲۰۰۰۰۰ ریال پیشنهاد شد.",
                    [])));
            }

            // Two add_to_cart calls in one round → AssistantTurnRunner.CartBatchReply (per-line outcomes).
            string argsOk = JsonSerializer.Serialize(new
            {
                product_id = oilId,
                quantity = 1,
                unit = "carton",
                only_available = true
            });
            string argsSkip = JsonSerializer.Serialize(new
            {
                product_id = Guid.Parse("cccccccc-cccc-cccc-cccc-cccccccccccc"),
                quantity = 1,
                unit = "carton",
                only_available = true
            });
            return Task.FromResult(Result.Success(new LlmCompletion(
                null,
                [
                    new LlmToolCall("c2", "add_to_cart", argsOk),
                    new LlmToolCall("c3", "add_to_cart", argsSkip)
                ])));
        }
    }

    private sealed class ScriptedTools(Guid oilId) : IAssistantToolRegistry
    {
        public List<string> ExecutedNames { get; } = [];

        public IReadOnlyList<object> Schemas { get; } =
        [
            new { name = "search_products" },
            new { name = "add_to_cart" }
        ];

        public bool IsKnown(string name) =>
            name is "search_products" or "add_to_cart";

        public bool IsMutating(string name) =>
            string.Equals(name, "add_to_cart", StringComparison.OrdinalIgnoreCase);

        public Task<Result<AssistantToolResult>> ExecuteAsync(
            string name,
            string argumentsJson,
            AssistantToolScope scope,
            CancellationToken cancellationToken)
        {
            ExecutedNames.Add(name);
            if (string.Equals(name, "search_products", StringComparison.OrdinalIgnoreCase))
            {
                string json = JsonSerializer.Serialize(new
                {
                    success = true,
                    items = new[]
                    {
                        new
                        {
                            productId = oilId,
                            name = "روغن مایع ۱",
                            brand = "تست",
                            price = 200_000m,
                            currency = "IRR",
                            vendorProductId = Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb"),
                            discountPercent = 15m,
                            group = "روغن مایع",
                            suggestionReason = "relevant_available",
                            orderabilityStatus = "orderable_for_requested",
                            orderable = true
                        }
                    }
                });
                return Task.FromResult(Result.Success(
                    new AssistantToolResult(name, argumentsJson, json, Mutating: false, Success: true)));
            }

            string addJson = JsonSerializer.Serialize(new
            {
                success = true,
                added = new[]
                {
                    new
                    {
                        productId = oilId,
                        name = "روغن مایع ۱",
                        unit = "کارتن",
                        requestedQuantity = 1,
                        addedQuantity = 12,
                        baseQuantity = 12
                    }
                },
                skipped = Array.Empty<object>(),
                replayed = false
            });
            return Task.FromResult(Result.Success(
                new AssistantToolResult(name, argumentsJson, addJson, Mutating: true, Success: true)));
        }

        public Task<Result<AssistantToolResult>> ExecuteAddProductsBatchAsync(
            IReadOnlyList<string> argumentsJson,
            AssistantToolScope scope,
            CancellationToken cancellationToken)
        {
            ExecutedNames.Add("add_to_cart");
            string addJson = JsonSerializer.Serialize(new
            {
                success = true,
                added = new[]
                {
                    new
                    {
                        productId = oilId,
                        name = "روغن مایع ۱",
                        unit = "کارتن",
                        requestedQuantity = 1,
                        addedQuantity = 12,
                        baseQuantity = 12
                    }
                },
                skipped = new[]
                {
                    new
                    {
                        productId = Guid.Parse("cccccccc-cccc-cccc-cccc-cccccccccccc"),
                        name = "روغن جامد",
                        unit = "کارتن",
                        requestedQuantity = 1,
                        addedQuantity = 0,
                        reasonCode = "insufficient_stock"
                    }
                },
                replayed = false
            });
            string args = argumentsJson.Count > 0 ? argumentsJson[0] : "{}";
            return Task.FromResult(Result.Success(
                new AssistantToolResult(
                    "add_to_cart",
                    args,
                    addJson,
                    Mutating: true,
                    Success: true)));
        }
    }

    private sealed class InMemoryAssistantRepository : IAssistantRepository
    {
        private readonly ConcurrentDictionary<Guid, Conversation> _conversations = new();
        private readonly ConcurrentDictionary<Guid, AgentTurn> _turns = new();
        private readonly List<ConversationMessage> _messages = [];

        public void AddConversation(Conversation conversation) =>
            _conversations[conversation.Id] = conversation;

        public Task<Conversation?> GetConversationAsync(Guid id, CancellationToken cancellationToken) =>
            Task.FromResult(_conversations.TryGetValue(id, out Conversation? value) ? value : null);

        public Task<IReadOnlyList<Conversation>> ListConversationsByIdsAsync(
            IReadOnlyCollection<Guid> ids,
            CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<Conversation>>(
                [.. ids.Select(id => _conversations.GetValueOrDefault(id)).Where(item => item is not null)!]);

        public Task<Conversation?> GetOpenConversationAsync(
            Guid userId,
            Guid customerId,
            Guid storeId,
            CancellationToken cancellationToken) =>
            Task.FromResult(_conversations.Values.FirstOrDefault(item =>
                item.UserId == userId
                && item.CustomerId == customerId
                && item.StoreId == storeId
                && item.Status == ConversationStatus.Open));

        public void AddMessage(ConversationMessage message) => _messages.Add(message);

        public void AddTurn(AgentTurn turn) => _turns[turn.Id] = turn;

        public Task<AgentTurn?> GetTurnAsync(Guid id, CancellationToken cancellationToken) =>
            Task.FromResult(_turns.TryGetValue(id, out AgentTurn? turn) ? turn : null);

        public Task<AgentTurn?> GetTurnByRequestIdAsync(
            Guid conversationId,
            string requestId,
            CancellationToken cancellationToken) =>
            Task.FromResult(_turns.Values.FirstOrDefault(item =>
                item.ConversationId == conversationId
                && string.Equals(item.RequestId, requestId, StringComparison.Ordinal)));

        public void AddMemory(CustomerMemory memory) => throw new NotSupportedException();

        public Task<CustomerMemory?> GetMemoryAsync(Guid id, CancellationToken cancellationToken) =>
            Task.FromResult<CustomerMemory?>(null);

        public Task<IReadOnlyList<CustomerMemory>> ListActiveMemoriesAsync(
            Guid customerId,
            Guid storeId,
            DateTime now,
            int limit,
            CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<CustomerMemory>>([]);

        public Task<IReadOnlyList<CustomerMemory>> ListCustomerMemoriesAsync(
            Guid customerId,
            Guid storeId,
            DateTime now,
            CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<CustomerMemory>>([]);

        public void RemoveMemory(CustomerMemory memory) => throw new NotSupportedException();

        public Task<AgentTurn?> GetProcessingTurnAsync(Guid conversationId, CancellationToken cancellationToken) =>
            Task.FromResult<AgentTurn?>(null);

        public void AddCheckoutPreview(CheckoutPreview preview) => throw new NotSupportedException();

        public Task<CheckoutPreview?> GetCheckoutPreviewByTokenAsync(
            string token,
            CancellationToken cancellationToken) =>
            Task.FromResult<CheckoutPreview?>(null);

        public Task<(IReadOnlyList<Conversation> Items, int Total)> SearchConversationsAsync(
            int page,
            int pageSize,
            Guid? userId,
            Guid? customerId,
            Guid? storeId,
            ConversationStatus? status,
            string? searchTerm,
            IReadOnlyCollection<Guid> matchedCustomerIds,
            IReadOnlyCollection<Guid> matchedUserIds,
            IReadOnlyCollection<Guid> matchedStoreIds,
            CancellationToken cancellationToken) =>
            Task.FromResult<(IReadOnlyList<Conversation>, int)>(([], 0));

        public Task<(IReadOnlyList<CustomerMemory> Items, int Total)> SearchMemoriesAsync(
            int page,
            int pageSize,
            Guid? customerId,
            Guid? storeId,
            MemoryStatus? status,
            string? searchTerm,
            IReadOnlyCollection<Guid> matchedCustomerIds,
            IReadOnlyCollection<Guid> matchedStoreIds,
            IReadOnlyCollection<Guid> matchedUserIds,
            CancellationToken cancellationToken) =>
            Task.FromResult<(IReadOnlyList<CustomerMemory>, int)>(([], 0));

        public Task<(IReadOnlyList<AgentTurn> Items, int Total)> SearchTurnsAsync(
            int page,
            int pageSize,
            Guid? conversationId,
            TurnStatus? status,
            string? searchTerm,
            CancellationToken cancellationToken) =>
            Task.FromResult<(IReadOnlyList<AgentTurn>, int)>(([], 0));

        public Task<(IReadOnlyList<ConversationMessage> Items, int Total)> SearchMessagesAsync(
            int page,
            int pageSize,
            Guid? conversationId,
            MessageRole? role,
            string? toolName,
            string? searchTerm,
            CancellationToken cancellationToken) =>
            Task.FromResult<(IReadOnlyList<ConversationMessage>, int)>(([], 0));

        public Task<IReadOnlyList<ConversationMessage>> ListMessagesForConversationAsync(
            Guid conversationId,
            int limit,
            CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<ConversationMessage>>(
                [.. _messages.Where(item => item.ConversationId == conversationId).TakeLast(limit)]);

        public Task<IReadOnlyList<AgentTurn>> ListTurnsForConversationAsync(
            Guid conversationId,
            CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<AgentTurn>>(
                [.. _turns.Values.Where(item => item.ConversationId == conversationId)]);

        public Task<IReadOnlyList<AgentTurn>> ListOrphanedTurnsAsync(
            DateTime olderThanUtc,
            int limit,
            CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<AgentTurn>>([]);

        public Task<IReadOnlyList<Conversation>> ListStaleLeasedConversationsAsync(
            DateTime olderThanUtc,
            int limit,
            CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<Conversation>>([]);

        public Task<int> PurgeClosedConversationsAsync(
            DateTime olderThanUtc,
            CancellationToken cancellationToken) =>
            Task.FromResult(0);

        public Task<int> PurgeRejectedMemoriesAsync(
            DateTime olderThanUtc,
            CancellationToken cancellationToken) =>
            Task.FromResult(0);

        public Task<int> PurgeToolMessagesAsync(
            DateTime olderThanUtc,
            CancellationToken cancellationToken) =>
            Task.FromResult(0);
    }

    private sealed class AllowAllCustomers : ICustomerStoreAccessApi
    {
        Task<bool> ICustomerStoreAccessApi.CanAccessStoreOrderHistoryAsync(
            Guid userId, Guid customerId, Guid storeId, CancellationToken cancellationToken) =>
            Task.FromResult(false);

        Task<Result<IReadOnlyList<Guid>>> ICustomerStoreAccessApi.GetOrderableVendorBranchIdsAsync(
            Guid userId,
            Guid customerId,
            Guid storeId,
            bool delegated,
            CancellationToken cancellationToken) =>
            Task.FromResult(Result.Failure<IReadOnlyList<Guid>>(
                Error.Problem("Customers.OrderableBranchesUnavailable", "Orderable branches are not available.")));

        Task<Result<IReadOnlyList<CustomerOrderableBranch>>> ICustomerStoreAccessApi.GetOrderableBranchesAsync(
            Guid userId,
            Guid customerId,
            Guid storeId,
            bool delegated,
            CancellationToken cancellationToken) =>
            Task.FromResult(Result.Success<IReadOnlyList<CustomerOrderableBranch>>([]));

        Task<Result> ICustomerStoreAccessApi.EnsurePricingScopeAsync(
            Guid? customerId,
            Guid? storeId,
            Guid userId,
            CancellationToken cancellationToken) =>
            Task.FromResult(Result.Failure(
                Error.Problem("Customers.PricingScopeUnavailable", "Pricing scope is not available.")));

        Task<VendorBranchAccessRequestStatus?> ICustomerStoreAccessApi.GetLatestVendorBranchAccessRequestStatusAsync(
            Guid storeId,
            Guid customerId,
            Guid vendorId,
            CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        Task<bool> ICustomerStoreAccessApi.CanAccessFinancialScopeAsync(
            Guid userId,
            Guid customerId,
            CancellationToken cancellationToken) =>
            Task.FromResult(false);

        Task<CustomerDiscountAudienceLookup> ICustomerStoreAccessApi.GetDiscountAudienceAsync(
            Guid userId,
            Guid customerId,
            Guid? storeId,
            bool delegated,
            CancellationToken cancellationToken) =>
            Task.FromResult(new CustomerDiscountAudienceLookup(false, null));

        Task<Result<bool>> ICustomerStoreAccessApi.CheckStoreAccessAsync(
            Guid userId, Guid customerId, Guid storeId, CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        Task<Result<bool>> ICustomerStoreAccessApi.ValidateActiveResourceScopeAsync(
            Guid customerId, Guid? storeId, CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        Task<Result<CustomerStorefrontAudience>> ICustomerStoreAccessApi.GetStorefrontAudienceForUserAsync(
            Guid userId, Guid customerId, Guid storeId, CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        Task<Result<CustomerDiscountCategories>> ICustomerStoreAccessApi.GetDiscountCategoriesAsync(
            Guid userId, Guid customerId, Guid? storeId, CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        Task<Result<VendorBranchAccessRequestStatus?>> ICustomerStoreAccessApi.LookupVendorBranchAccessRequestStatusAsync(
            Guid storeId, Guid customerId, Guid vendorId, CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public Task<bool> IsStoreAccessibleAsync(
            Guid userId,
            Guid customerId,
            Guid storeId,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(true);



        public Task<CustomerStorefrontAudienceLookup> GetStorefrontAudienceAsync(
            Guid userId,
            Guid customerId,
            Guid storeId,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(new CustomerStorefrontAudienceLookup(
                CustomerStorefrontAudienceStatus.Accessible,
                new CustomerStorefrontAudience(customerId, storeId, [], [])));

    }

    private sealed class DefaultIdentity : IIdentityApi
    {
        public Task<Result<IdentityProductCategoryGrant>> GetUserProductCategoryGrantAsync(
            Guid userId,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(Result.Success(new IdentityProductCategoryGrant(false, [])));
    }

    private sealed class NoopUnitOfWork : IUnitOfWork
    {
        public Task<int> SaveChangesAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult(0);
    }

    private sealed class FixedClock(DateTime utc) : IDateTimeProvider
    {
        public DateTime UtcNow => utc;

        public DateTime Now => utc;
    }

    private sealed class AllowAllLimiter : IAssistantRateLimiter
    {
        public Task<Result> ReserveTurnAsync(
            Guid userId,
            Guid customerId,
            CancellationToken cancellationToken) =>
            Task.FromResult(Result.Success());

        public Task<Result> ReserveProviderAsync(CancellationToken cancellationToken) =>
            Task.FromResult(Result.Success());
    }

    private sealed class PassthroughClaimGuard : IClaimGuard
    {
        public string Sanitize(
            string userText,
            string assistantText,
            ClaimEvidence evidence,
            string mode = "enforce") =>
            assistantText;
    }

    private sealed class NoopAnalytics : IAssistantAnalytics
    {
        public Task RecordToolAsync(
            string toolName,
            string argumentsJson,
            string resultJson,
            Guid userId,
            Guid customerId,
            Guid storeId,
            string bearer,
            CancellationToken cancellationToken) =>
            Task.CompletedTask;
    }

    private sealed class NoopOutbound : IAssistantOutbound
    {
        public Task<Result> NotifyOrderPlacedAsync(
            Guid userId,
            string ordersText,
            string bearer,
            CancellationToken cancellationToken) =>
            Task.FromResult(Result.Success());

        public Task<Result> NotifyVisitFollowupAsync(
            Guid userId,
            string templateKey,
            string bearer,
            CancellationToken cancellationToken) =>
            Task.FromResult(Result.Success());
    }
}
