using OrderPro.BuildingBlocks.Infrastructure.Data;
using OrderPro.Modules.Assistant.Domain;
using OrderPro.Modules.Assistant.Domain.Conversations;
using OrderPro.Modules.Assistant.Domain.CheckoutPreviews;
using OrderPro.Modules.Assistant.Infrastructure.Database;

namespace OrderPro.Modules.Assistant.Infrastructure.Turns.Commands;

internal sealed class AgentTurnCommandRepository(CommandRepositoryContext<AssistantDbContext> context)
    : GenericCommandRepository<AgentTurn, Guid, AssistantDbContext>(context), IAgentTurnCommandRepository
{
    public Task<AgentTurn?> GetTurnByRequestIdAsync(Guid conversationId, string requestId, CancellationToken cancellationToken) =>
        FirstRelatedAsync<AgentTurn>(item => item.ConversationId == conversationId && item.RequestId == requestId, cancellationToken);

    public Task<AgentTurn?> GetProcessingTurnAsync(Guid conversationId, CancellationToken cancellationToken) =>
        FirstDescendingWhereAsync(item => item.ConversationId == conversationId && item.Status == TurnStatus.Running, item => item.CreatedAtUtc, item => item.CreatedAtUtc, cancellationToken);

    public async Task<IReadOnlyList<AgentTurn>> ListOrphanedTurnsAsync(DateTime olderThanUtc, int limit, CancellationToken cancellationToken) =>
        await LoadOrderedWhereAsync(item => item.Status == TurnStatus.Running && item.CreatedAtUtc < olderThanUtc, item => item.CreatedAtUtc, Math.Clamp(limit, 1, 200), cancellationToken);
}
