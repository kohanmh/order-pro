using OrderPro.BuildingBlocks.Infrastructure.Data;
using OrderPro.Modules.Assistant.Domain;
using OrderPro.Modules.Assistant.Domain.Conversations;
using OrderPro.Modules.Assistant.Domain.CheckoutPreviews;
using OrderPro.Modules.Assistant.Infrastructure.Database;

namespace OrderPro.Modules.Assistant.Infrastructure.Messages.Commands;

internal sealed class ConversationMessageCommandRepository(CommandRepositoryContext<AssistantDbContext> context)
    : GenericCommandRepository<ConversationMessage, Guid, AssistantDbContext>(context), IConversationMessageCommandRepository
{
    public async Task<IReadOnlyList<ConversationMessage>> ListMessagesForConversationAsync(Guid conversationId, int limit, CancellationToken cancellationToken) =>
        await LoadOrderedWhereAsync(item => item.ConversationId == conversationId, item => item.CreatedAtUtc, item => item.Id, Math.Clamp(limit, 1, 500), cancellationToken);

    public async Task<int> PurgeToolMessagesAsync(DateTime olderThanUtc, CancellationToken cancellationToken)
    {
        List<ConversationMessage> rows = await LoadTopWhereAsync(item => item.Role == MessageRole.Tool && item.CreatedAtUtc < olderThanUtc, 500, cancellationToken);
        RemoveRelatedRange(rows);
        return rows.Count;
    }
}
