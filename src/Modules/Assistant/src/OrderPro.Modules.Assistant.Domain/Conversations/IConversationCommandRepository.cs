using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Assistant.Domain.Conversations;
using OrderPro.Modules.Assistant.Domain.CheckoutPreviews;

namespace OrderPro.Modules.Assistant.Domain;

public interface IConversationCommandRepository : IGenericCommandRepository<Conversation, Guid>
{
    Task<Conversation?> GetOpenConversationAsync(Guid userId, Guid customerId, Guid storeId, CancellationToken cancellationToken);
    Task<IReadOnlyList<Conversation>> ListStaleLeasedConversationsAsync(DateTime olderThanUtc, int limit, CancellationToken cancellationToken);
    Task<int> PurgeClosedConversationsAsync(DateTime olderThanUtc, CancellationToken cancellationToken);
}
