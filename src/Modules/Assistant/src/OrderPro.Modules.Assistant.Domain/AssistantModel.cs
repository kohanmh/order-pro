using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Assistant.Domain.Conversations;
using OrderPro.Modules.Assistant.Domain.CheckoutPreviews;

namespace OrderPro.Modules.Assistant.Domain;

public static class AssistantErrors
{
    public static readonly Error Invalid = Error.Problem("Assistant.Invalid", "The assistant request is invalid");
    public static readonly Error NotFound = Error.NotFound("Assistant.NotFound", "The assistant record was not found");
    public static readonly Error CheckoutFailed = Error.Problem("Assistant.CheckoutFailed", "Ordering checkout did not accept the request");
    public static readonly Error ProviderUnavailable = Error.Failure("Assistant.ProviderUnavailable", "LLM provider is not configured");
    public static readonly Error ProviderTimeout = Error.Failure("Assistant.ProviderTimeout", "LLM provider timed out");
    public static readonly Error ConversationBusy = Error.Conflict("Assistant.ConversationBusy", "Conversation is busy processing another turn");
    public static readonly Error LeaseLost = Error.Conflict("Assistant.LeaseLost", "Conversation lease was lost");
    public static readonly Error IdempotencyConflict = Error.Conflict("Assistant.IdempotencyConflict", "Idempotency key was reused with a different message");
    public static readonly Error RateLimited = Error.Problem("Assistant.RateLimited", "Assistant rate limit exceeded");
    public static readonly Error ScopeMismatch = Error.Problem("Assistant.ScopeMismatch", "Conversation scope does not match the request");
    public static readonly Error UnknownTool = Error.Problem("Assistant.UnknownTool", "Unknown assistant tool");
    public static readonly Error ToolDenied = Error.Problem("Assistant.ToolDenied", "Tool call was denied for this scope");
    public static readonly Error DependencyUnavailable = Error.Failure(
        "Assistant.DependencyUnavailable",
        "An optional assistant dependency was unavailable");
    public static readonly Error PreviewInvalid = Error.Problem("Assistant.PreviewInvalid", "Checkout preview token is invalid or expired");
    public static readonly Error PaymentMethodRequired = Error.Problem("Assistant.PaymentMethodRequired", "A valid payment method is required to confirm checkout");
    public static readonly Error DeliveryMethodRequired = Error.Problem("Assistant.DeliveryMethodRequired", "A valid delivery method is required to confirm checkout");
    public static readonly Error VendorBranchRequired = Error.Problem("Assistant.VendorBranchRequired", "A vendor branch is required to preview or confirm one basket");
    public static readonly Error Forbidden = Error.Problem("Assistant.Forbidden", "Assistant admin permission is required");
    public static readonly Error Disabled = Error.Problem("Assistant.Disabled", "The sales assistant is disabled");
    public static readonly Error MemoryConfirmationConflict = Error.Conflict(
        "Assistant.MemoryConfirmationConflict",
        "This preference changed after it was shown; review the new value and confirm again");
}

public enum MessageRole
{
    User = 1,
    Assistant = 2,
    Tool = 3
}

public enum TurnStatus
{
    Queued = 1,
    Running = 2,
    Completed = 3,
    Failed = 4
}

public enum BusinessActionStatus
{
    None = 0,
    Succeeded = 1,
    Failed = 2
}

public enum MemoryStatus
{
    Proposed = 1,
    Confirmed = 2,
    Rejected = 3
}

public enum MemoryCategory
{
    OrderSchedule = 1,
    PreferredBrand = 2,
    AvoidedBrand = 3,
    PreferredProduct = 4,
    Packaging = 5,
    Delivery = 6
}

public interface IAssistantRepository
{
    void AddConversation(Conversation conversation);
    Task<Conversation?> GetConversationAsync(Guid id, CancellationToken cancellationToken);
    Task<IReadOnlyList<Conversation>> ListConversationsByIdsAsync(
        IReadOnlyCollection<Guid> ids,
        CancellationToken cancellationToken);
    Task<Conversation?> GetOpenConversationAsync(
        Guid userId,
        Guid customerId,
        Guid storeId,
        CancellationToken cancellationToken);
    void AddMessage(ConversationMessage message);
    void AddTurn(AgentTurn turn);
    Task<AgentTurn?> GetTurnAsync(Guid id, CancellationToken cancellationToken);
    Task<AgentTurn?> GetTurnByRequestIdAsync(Guid conversationId, string requestId, CancellationToken cancellationToken);
    void AddMemory(CustomerMemory memory);
    Task<CustomerMemory?> GetMemoryAsync(Guid id, CancellationToken cancellationToken);
    Task<IReadOnlyList<CustomerMemory>> ListActiveMemoriesAsync(
        Guid customerId,
        Guid storeId,
        DateTime now,
        int limit,
        CancellationToken cancellationToken);
    Task<IReadOnlyList<CustomerMemory>> ListCustomerMemoriesAsync(
        Guid customerId,
        Guid storeId,
        DateTime now,
        CancellationToken cancellationToken);
    void RemoveMemory(CustomerMemory memory);
    Task<AgentTurn?> GetProcessingTurnAsync(Guid conversationId, CancellationToken cancellationToken);
    void AddCheckoutPreview(CheckoutPreview preview);
    Task<CheckoutPreview?> GetCheckoutPreviewByTokenAsync(string token, CancellationToken cancellationToken);
    Task<(IReadOnlyList<Conversation> Items, int Total)> SearchConversationsAsync(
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
        CancellationToken cancellationToken);
    Task<(IReadOnlyList<CustomerMemory> Items, int Total)> SearchMemoriesAsync(
        int page,
        int pageSize,
        Guid? customerId,
        Guid? storeId,
        MemoryStatus? status,
        string? searchTerm,
        IReadOnlyCollection<Guid> matchedCustomerIds,
        IReadOnlyCollection<Guid> matchedStoreIds,
        IReadOnlyCollection<Guid> matchedUserIds,
        CancellationToken cancellationToken);
    Task<(IReadOnlyList<AgentTurn> Items, int Total)> SearchTurnsAsync(
        int page,
        int pageSize,
        Guid? conversationId,
        TurnStatus? status,
        string? searchTerm,
        CancellationToken cancellationToken);
    Task<(IReadOnlyList<ConversationMessage> Items, int Total)> SearchMessagesAsync(
        int page,
        int pageSize,
        Guid? conversationId,
        MessageRole? role,
        string? toolName,
        string? searchTerm,
        CancellationToken cancellationToken);
    Task<IReadOnlyList<ConversationMessage>> ListMessagesForConversationAsync(
        Guid conversationId,
        int limit,
        CancellationToken cancellationToken);
    Task<IReadOnlyList<AgentTurn>> ListTurnsForConversationAsync(
        Guid conversationId,
        CancellationToken cancellationToken);
    Task<IReadOnlyList<AgentTurn>> ListOrphanedTurnsAsync(DateTime olderThanUtc, int limit, CancellationToken cancellationToken);
    Task<IReadOnlyList<Conversation>> ListStaleLeasedConversationsAsync(DateTime olderThanUtc, int limit, CancellationToken cancellationToken);
    Task<int> PurgeClosedConversationsAsync(DateTime olderThanUtc, CancellationToken cancellationToken);
    Task<int> PurgeRejectedMemoriesAsync(DateTime olderThanUtc, CancellationToken cancellationToken);
    Task<int> PurgeToolMessagesAsync(DateTime olderThanUtc, CancellationToken cancellationToken);
}
