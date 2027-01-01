using OrderPro.BuildingBlocks.Infrastructure.Data;
using OrderPro.Modules.Assistant.Domain;
using OrderPro.Modules.Assistant.Domain.Conversations;
using OrderPro.Modules.Assistant.Domain.CheckoutPreviews;
using OrderPro.Modules.Assistant.Infrastructure.Database;

namespace OrderPro.Modules.Assistant.Infrastructure.Conversations.Commands;

internal sealed class ConversationCommandRepository(CommandRepositoryContext<AssistantDbContext> context)
    : GenericCommandRepository<Conversation, Guid, AssistantDbContext>(context), IConversationCommandRepository
{
    public Task<Conversation?> GetOpenConversationAsync(Guid userId, Guid customerId, Guid storeId, CancellationToken cancellationToken) =>
        FirstRelatedAsync<Conversation>(item => item.UserId == userId && item.CustomerId == customerId && item.StoreId == storeId && item.Status == ConversationStatus.Open, cancellationToken);

    public async Task<IReadOnlyList<Conversation>> ListStaleLeasedConversationsAsync(DateTime olderThanUtc, int limit, CancellationToken cancellationToken) =>
        await LoadOrderedWhereAsync(item => item.ProcessingStartedAtUtc != null && item.ProcessingStartedAtUtc < olderThanUtc, item => item.ProcessingStartedAtUtc, Math.Clamp(limit, 1, 200), cancellationToken);

    public async Task<int> PurgeClosedConversationsAsync(DateTime olderThanUtc, CancellationToken cancellationToken)
    {
        List<Conversation> rows = await LoadTopWhereAsync(item => item.Status == ConversationStatus.Closed && item.UpdatedAtUtc < olderThanUtc, 200, cancellationToken);
        if (rows.Count == 0)
        {
            return 0;
        }
        Guid[] ids = [.. rows.Select(item => item.Id)];
        RemoveRelatedRange(await LoadRelatedAsync<ConversationMessage>(item => ids.Contains(item.ConversationId), cancellationToken));
        RemoveRelatedRange(await LoadRelatedAsync<AgentTurn>(item => ids.Contains(item.ConversationId), cancellationToken));
        RemoveRelatedRange(rows);
        return rows.Count;
    }
}
