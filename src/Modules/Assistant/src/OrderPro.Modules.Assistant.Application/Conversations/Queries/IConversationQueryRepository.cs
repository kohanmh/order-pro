using OrderPro.BuildingBlocks.Application.Data;

using OrderPro.Modules.Assistant.Domain;
using OrderPro.Modules.Assistant.Domain.Conversations;

namespace OrderPro.Modules.Assistant.Application.Conversations.Queries;

public interface IConversationQueryRepository : IQueryRepository
{
    Task<Conversation?> GetConversationAsync(Guid id, CancellationToken cancellationToken);
    Task<Conversation?> GetOpenConversationAsync(
        Guid userId,
        Guid customerId,
        Guid storeId,
        CancellationToken cancellationToken);
    Task<IReadOnlyList<Conversation>> ListConversationsByIdsAsync(
        IReadOnlyCollection<Guid> ids,
        CancellationToken cancellationToken);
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
}
