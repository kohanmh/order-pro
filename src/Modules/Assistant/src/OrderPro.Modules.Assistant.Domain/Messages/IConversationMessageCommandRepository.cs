using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Assistant.Domain.Conversations;
using OrderPro.Modules.Assistant.Domain.CheckoutPreviews;

namespace OrderPro.Modules.Assistant.Domain;

public interface IConversationMessageCommandRepository : IGenericCommandRepository<ConversationMessage, Guid>
{
    Task<IReadOnlyList<ConversationMessage>> ListMessagesForConversationAsync(Guid conversationId, int limit, CancellationToken cancellationToken);
    Task<int> PurgeToolMessagesAsync(DateTime olderThanUtc, CancellationToken cancellationToken);
}
