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

public sealed class AssistantPhase2ModelPathTests
{
    [Fact]
    public async Task Cart_then_discount_suggestions_reaches_the_model_with_cart_id()
    {
        var cartId = Guid.Parse("dddddddd-dddd-dddd-dddd-dddddddddddd");
        var llm = new RecordingLlm(cartId);
        var runner = new AssistantTurnRunner(
            new MemoryStore(),
            new OpenCustomers(),
            new OpenIdentity(),
            new NoopWork(),
            new FixedClock(new DateTime(2026, 12, 28, 8, 0, 0, DateTimeKind.Utc)),
            llm,
            new CartTools(cartId),
            new OpenLimiter(),
            new PassGuard(),
            new NoopAnalytics(),
            new NoopOutbound(),
            new AssistantRuntimeOptions { MaxRounds = 4, MaxToolCalls = 6, LeaseSeconds = 60 });

        Result<AssistantTurnOutcome> turn = await runner.RunAsync(
            new AssistantTurnRequest(
                Guid.NewGuid(),
                Guid.Empty,
                Guid.NewGuid(),
                Guid.NewGuid(),
                "token",
                "پیشنهاد تخفیف سبد را بگو",
                "phase2-cart-suggest-01",
                CreateConversationIfMissing: true,
                Permissions: new HashSet<string>(StringComparer.Ordinal)
                {
                    "customer-assistant:write",
                    "customer-carts:write",
                    "customer-promotions:read",
                    "customer-catalog:read",
                    "customer-pricing:read",
                    "customer-orders:read",
                    "customer-checkout:write",
                    "customer-finance:read"
                }),
            TestContext.Current.CancellationToken);

        Assert.True(turn.IsSuccess, turn.IsFailure ? turn.Error.Description : null);
        Assert.Contains(llm.ToolMessages, message => message.Contains("cartId", StringComparison.Ordinal) && message.Contains(cartId.ToString(), StringComparison.OrdinalIgnoreCase));
        Assert.Contains(llm.ToolMessages, message => message.Contains("additionalPayableMinorUnits", StringComparison.Ordinal) && message.Contains("1500", StringComparison.Ordinal));
        Assert.DoesNotContain(llm.SeenUserText, text => text.Contains(cartId.ToString(), StringComparison.OrdinalIgnoreCase));
    }

    private sealed class RecordingLlm(Guid cartId) : IAssistantLlmClient
    {
        public List<string> ToolMessages { get; } = [];

        public List<string> SeenUserText { get; } = [];

        public bool IsConfigured => true;

        public LlmCallTrace LastTrace { get; } = new(1, 1, 200, Model: "scripted");

        public Task<Result<LlmCompletion>> CompleteAsync(
            IReadOnlyList<LlmChatMessage> messages,
            IReadOnlyList<object> toolSchemas,
            TimeSpan timeout,
            CancellationToken cancellationToken)
        {
            SeenUserText.AddRange(messages.Where(item => item.Role == "user").Select(item => item.Content));
            ToolMessages.AddRange(messages.Where(item => item.Role == "tool").Select(item => item.Content));
            if (toolSchemas.Count == 0)
            {
                return Task.FromResult(Result.Success(new LlmCompletion("پیشنهاد آماده است.", [])));
            }

            bool sawCart = messages.Any(item => item.Role == "tool" && item.Name == "get_cart");
            bool sawSuggestion = messages.Any(item => item.Role == "tool" && item.Name == "get_cart_discount_suggestions");
            if (!sawCart)
            {
                return Task.FromResult(Result.Success(new LlmCompletion(null, [new LlmToolCall("c1", "get_cart", "{}")])));
            }

            if (!sawSuggestion)
            {
                string cartMessage = messages.Last(item => item.Name == "get_cart").Content;
                Assert.Contains(cartId.ToString(), cartMessage, StringComparison.OrdinalIgnoreCase);
                return Task.FromResult(Result.Success(new LlmCompletion(
                    null,
                    [new LlmToolCall("c2", "get_cart_discount_suggestions", "{}")])));
            }

            return Task.FromResult(Result.Success(new LlmCompletion("پیشنهاد تخفیف خوانده شد.", [])));
        }
    }

    private sealed class CartTools(Guid cartId) : IAssistantToolRegistry
    {
        public IReadOnlyList<object> Schemas { get; } = [new { name = "get_cart" }, new { name = "get_cart_discount_suggestions" }];

        public bool IsKnown(string name) => name is "get_cart" or "get_cart_discount_suggestions";

        public bool IsMutating(string name) => false;

        public Task<Result<AssistantToolResult>> ExecuteAsync(string name, string argumentsJson, AssistantToolScope scope, CancellationToken cancellationToken)
        {
            string json = name == "get_cart"
                ? $$"""{"id":"{{cartId}}","payableMinorUnits":300,"items":[]}"""
                : """{"status":"available","suggestions":[{"suggestionId":"aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa","additionalPayableMinorUnits":1500,"actions":[{"productId":"aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa","targetQuantity":12}]}]}""";
            return Task.FromResult(Result.Success(new AssistantToolResult(name, argumentsJson, json, false, true)));
        }

        public Task<Result<AssistantToolResult>> ExecuteAddProductsBatchAsync(IReadOnlyList<string> argumentsJson, AssistantToolScope scope, CancellationToken cancellationToken) =>
            throw new NotSupportedException();
    }

    private sealed class MemoryStore : IAssistantRepository
    {
        private readonly Dictionary<Guid, Conversation> conversations = [];
        private readonly Dictionary<Guid, AgentTurn> turns = [];
        private readonly List<ConversationMessage> messages = [];

        public void AddConversation(Conversation conversation) => conversations[conversation.Id] = conversation;
        public Task<Conversation?> GetConversationAsync(Guid id, CancellationToken cancellationToken) => Task.FromResult(conversations.GetValueOrDefault(id));
        public Task<IReadOnlyList<Conversation>> ListConversationsByIdsAsync(IReadOnlyCollection<Guid> ids, CancellationToken cancellationToken) => Task.FromResult<IReadOnlyList<Conversation>>([]);
        public Task<Conversation?> GetOpenConversationAsync(Guid userId, Guid customerId, Guid storeId, CancellationToken cancellationToken) =>
            Task.FromResult(conversations.Values.FirstOrDefault(item => item.UserId == userId && item.CustomerId == customerId && item.StoreId == storeId));
        public void AddMessage(ConversationMessage message) => messages.Add(message);
        public void AddTurn(AgentTurn turn) => turns[turn.Id] = turn;
        public Task<AgentTurn?> GetTurnAsync(Guid id, CancellationToken cancellationToken) => Task.FromResult(turns.GetValueOrDefault(id));
        public Task<AgentTurn?> GetTurnByRequestIdAsync(Guid conversationId, string requestId, CancellationToken cancellationToken) =>
            Task.FromResult(turns.Values.FirstOrDefault(item => item.ConversationId == conversationId && item.RequestId == requestId));
        public void AddMemory(CustomerMemory memory) { }
        public Task<CustomerMemory?> GetMemoryAsync(Guid id, CancellationToken cancellationToken) => Task.FromResult<CustomerMemory?>(null);
        public Task<IReadOnlyList<CustomerMemory>> ListActiveMemoriesAsync(Guid customerId, Guid storeId, DateTime now, int limit, CancellationToken cancellationToken) => Task.FromResult<IReadOnlyList<CustomerMemory>>([]);
        public Task<IReadOnlyList<CustomerMemory>> ListCustomerMemoriesAsync(Guid customerId, Guid storeId, DateTime now, CancellationToken cancellationToken) => Task.FromResult<IReadOnlyList<CustomerMemory>>([]);
        public void RemoveMemory(CustomerMemory memory) { }
        public Task<AgentTurn?> GetProcessingTurnAsync(Guid conversationId, CancellationToken cancellationToken) => Task.FromResult<AgentTurn?>(null);
        public void AddCheckoutPreview(CheckoutPreview preview) { }
        public Task<CheckoutPreview?> GetCheckoutPreviewByTokenAsync(string token, CancellationToken cancellationToken) => Task.FromResult<CheckoutPreview?>(null);
        public Task<(IReadOnlyList<Conversation> Items, int Total)> SearchConversationsAsync(int page, int pageSize, Guid? userId, Guid? customerId, Guid? storeId, ConversationStatus? status, string? searchTerm, IReadOnlyCollection<Guid> matchedCustomerIds, IReadOnlyCollection<Guid> matchedUserIds, IReadOnlyCollection<Guid> matchedStoreIds, CancellationToken cancellationToken) => Task.FromResult<(IReadOnlyList<Conversation>, int)>(([], 0));
        public Task<(IReadOnlyList<CustomerMemory> Items, int Total)> SearchMemoriesAsync(int page, int pageSize, Guid? customerId, Guid? storeId, MemoryStatus? status, string? searchTerm, IReadOnlyCollection<Guid> matchedCustomerIds, IReadOnlyCollection<Guid> matchedStoreIds, IReadOnlyCollection<Guid> matchedUserIds, CancellationToken cancellationToken) => Task.FromResult<(IReadOnlyList<CustomerMemory>, int)>(([], 0));
        public Task<(IReadOnlyList<AgentTurn> Items, int Total)> SearchTurnsAsync(int page, int pageSize, Guid? conversationId, TurnStatus? status, string? searchTerm, CancellationToken cancellationToken) => Task.FromResult<(IReadOnlyList<AgentTurn>, int)>(([], 0));
        public Task<(IReadOnlyList<ConversationMessage> Items, int Total)> SearchMessagesAsync(int page, int pageSize, Guid? conversationId, MessageRole? role, string? toolName, string? searchTerm, CancellationToken cancellationToken) => Task.FromResult<(IReadOnlyList<ConversationMessage>, int)>(([], 0));
        public Task<IReadOnlyList<ConversationMessage>> ListMessagesForConversationAsync(Guid conversationId, int limit, CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<ConversationMessage>>([.. messages.Where(item => item.ConversationId == conversationId).TakeLast(limit)]);
        public Task<IReadOnlyList<AgentTurn>> ListTurnsForConversationAsync(Guid conversationId, CancellationToken cancellationToken) => Task.FromResult<IReadOnlyList<AgentTurn>>([]);
        public Task<IReadOnlyList<AgentTurn>> ListOrphanedTurnsAsync(DateTime olderThanUtc, int limit, CancellationToken cancellationToken) => Task.FromResult<IReadOnlyList<AgentTurn>>([]);
        public Task<IReadOnlyList<Conversation>> ListStaleLeasedConversationsAsync(DateTime olderThanUtc, int limit, CancellationToken cancellationToken) => Task.FromResult<IReadOnlyList<Conversation>>([]);
        public Task<int> PurgeClosedConversationsAsync(DateTime olderThanUtc, CancellationToken cancellationToken) => Task.FromResult(0);
        public Task<int> PurgeRejectedMemoriesAsync(DateTime olderThanUtc, CancellationToken cancellationToken) => Task.FromResult(0);
        public Task<int> PurgeToolMessagesAsync(DateTime olderThanUtc, CancellationToken cancellationToken) => Task.FromResult(0);
    }

    private sealed class OpenCustomers : ICustomerStoreAccessApi
    {
        public Task<bool> IsStoreAccessibleAsync(Guid userId, Guid customerId, Guid storeId, CancellationToken cancellationToken = default) => Task.FromResult(true);
        public Task<Result<IReadOnlyList<CustomerOrderableBranch>>> GetOrderableBranchesAsync(Guid userId, Guid customerId, Guid storeId, bool delegated = false, CancellationToken cancellationToken = default) =>
            Task.FromResult(Result.Success<IReadOnlyList<CustomerOrderableBranch>>([]));
        public Task<CustomerStorefrontAudienceLookup> GetStorefrontAudienceAsync(Guid userId, Guid customerId, Guid storeId, CancellationToken cancellationToken = default) =>
            Task.FromResult(new CustomerStorefrontAudienceLookup(
                CustomerStorefrontAudienceStatus.Accessible,
                new CustomerStorefrontAudience(customerId, storeId, [], [])));
    
        Task<bool> ICustomerStoreAccessApi.CanAccessStoreOrderHistoryAsync(
        Guid userId, Guid customerId, Guid storeId, CancellationToken cancellationToken) => throw new NotSupportedException();

        Task<Result<IReadOnlyList<Guid>>> ICustomerStoreAccessApi.GetOrderableVendorBranchIdsAsync(
        Guid userId,
        Guid customerId,
        Guid storeId,
        bool delegated,
        CancellationToken cancellationToken) => throw new NotSupportedException();

        Task<Result> ICustomerStoreAccessApi.EnsurePricingScopeAsync(
        Guid? customerId,
        Guid? storeId,
        Guid userId,
        CancellationToken cancellationToken) => throw new NotSupportedException();

        Task<VendorBranchAccessRequestStatus?> ICustomerStoreAccessApi.GetLatestVendorBranchAccessRequestStatusAsync(
        Guid storeId,
        Guid customerId,
        Guid vendorId,
        CancellationToken cancellationToken) => throw new NotSupportedException();

        Task<bool> ICustomerStoreAccessApi.CanAccessFinancialScopeAsync(
        Guid userId,
        Guid customerId,
        CancellationToken cancellationToken) => throw new NotSupportedException();

        Task<CustomerDiscountAudienceLookup> ICustomerStoreAccessApi.GetDiscountAudienceAsync(
        Guid userId,
        Guid customerId,
        Guid? storeId,
        bool delegated,
        CancellationToken cancellationToken) => throw new NotSupportedException();

        Task<Result<bool>> ICustomerStoreAccessApi.CheckStoreAccessAsync(
        Guid userId, Guid customerId, Guid storeId, CancellationToken cancellationToken) => throw new NotSupportedException();

        Task<Result<bool>> ICustomerStoreAccessApi.ValidateActiveResourceScopeAsync(
        Guid customerId, Guid? storeId, CancellationToken cancellationToken) => throw new NotSupportedException();

        Task<Result<CustomerStorefrontAudience>> ICustomerStoreAccessApi.GetStorefrontAudienceForUserAsync(
        Guid userId, Guid customerId, Guid storeId, CancellationToken cancellationToken) => throw new NotSupportedException();

        Task<Result<CustomerDiscountCategories>> ICustomerStoreAccessApi.GetDiscountCategoriesAsync(
        Guid userId, Guid customerId, Guid? storeId, CancellationToken cancellationToken) => throw new NotSupportedException();

        Task<Result<VendorBranchAccessRequestStatus?>> ICustomerStoreAccessApi.LookupVendorBranchAccessRequestStatusAsync(
        Guid storeId, Guid customerId, Guid vendorId, CancellationToken cancellationToken) => throw new NotSupportedException();
    }

    private sealed class OpenIdentity : IIdentityApi
    {
        public Task<Result<IdentityProductCategoryGrant>> GetUserProductCategoryGrantAsync(Guid userId, CancellationToken cancellationToken = default) =>
            Task.FromResult(Result.Success(new IdentityProductCategoryGrant(false, [])));
    }

    private sealed class NoopWork : IUnitOfWork
    {
        public Task<int> SaveChangesAsync(CancellationToken cancellationToken = default) => Task.FromResult(0);
    }

    private sealed class FixedClock(DateTime utc) : IDateTimeProvider
    {
        public DateTime UtcNow => utc;
        public DateTime Now => utc;
    }

    private sealed class OpenLimiter : IAssistantRateLimiter
    {
        public Task<Result> ReserveTurnAsync(Guid userId, Guid customerId, CancellationToken cancellationToken) => Task.FromResult(Result.Success());
        public Task<Result> ReserveProviderAsync(CancellationToken cancellationToken) => Task.FromResult(Result.Success());
    }

    private sealed class PassGuard : IClaimGuard
    {
        public string Sanitize(string userText, string assistantText, ClaimEvidence evidence, string mode = "enforce") => assistantText;
    }

    private sealed class NoopAnalytics : IAssistantAnalytics
    {
        public Task RecordToolAsync(string toolName, string argumentsJson, string resultJson, Guid userId, Guid customerId, Guid storeId, string bearer, CancellationToken cancellationToken) => Task.CompletedTask;
    }

    private sealed class NoopOutbound : IAssistantOutbound
    {
        public Task<Result> NotifyOrderPlacedAsync(Guid userId, string ordersText, string bearer, CancellationToken cancellationToken) => Task.FromResult(Result.Success());
        public Task<Result> NotifyVisitFollowupAsync(Guid userId, string templateKey, string bearer, CancellationToken cancellationToken) => Task.FromResult(Result.Success());
    }
}
