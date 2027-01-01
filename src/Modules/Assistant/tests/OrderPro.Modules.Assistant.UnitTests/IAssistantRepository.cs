using OrderPro.Modules.Assistant.Domain.Conversations;
using OrderPro.Modules.Assistant.Domain.CheckoutPreviews;
namespace OrderPro.Modules.Assistant.Domain;

internal interface IAssistantRepository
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
