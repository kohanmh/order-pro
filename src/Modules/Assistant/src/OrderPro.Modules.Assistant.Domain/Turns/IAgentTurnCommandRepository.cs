using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Assistant.Domain.Conversations;
using OrderPro.Modules.Assistant.Domain.CheckoutPreviews;

namespace OrderPro.Modules.Assistant.Domain;

public interface IAgentTurnCommandRepository : IGenericCommandRepository<AgentTurn, Guid>
{
    Task<AgentTurn?> GetTurnByRequestIdAsync(Guid conversationId, string requestId, CancellationToken cancellationToken);
    Task<AgentTurn?> GetProcessingTurnAsync(Guid conversationId, CancellationToken cancellationToken);
    Task<IReadOnlyList<AgentTurn>> ListOrphanedTurnsAsync(DateTime olderThanUtc, int limit, CancellationToken cancellationToken);
}
